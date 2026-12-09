// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Text.Json.Serialization.Metadata;
using Core.IO.Files;
using Core.Platform;
using Core.Results;
using Core.Serialization.Codecs;
using Core.Serialization.Documents;
using Core.Serialization.Mapping;
using Microsoft.Win32.SafeHandles;

namespace Core.Serialization.Storage;

public sealed class DataFileStore
{
    private readonly string _directory;
    private readonly Func<SafeFileHandle, Memory<byte>, long, int> _readChunk;
    private readonly IAtomicFileWriterFactory _atomicFiles;
    private readonly IFileSystem _fileSystem;

    public DataFileStore(string directory, IAtomicFileWriterFactory atomicFiles, IFileSystem fileSystem)
        : this(directory, static (handle, buffer, offset) => RandomAccess.Read(handle, buffer.Span, offset), atomicFiles, fileSystem)
    {
    }

    internal DataFileStore(
        string directory,
        Func<SafeFileHandle, Memory<byte>, long, int> readChunk,
        IAtomicFileWriterFactory atomicFiles,
        IFileSystem fileSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(readChunk);
        ArgumentNullException.ThrowIfNull(atomicFiles);
        ArgumentNullException.ThrowIfNull(fileSystem);

        _directory = directory;
        _readChunk = readChunk;
        _atomicFiles = atomicFiles;
        _fileSystem = fileSystem;
    }

    public const long DefaultMaxFileBytes = 268_435_456;

    public string Directory => _directory;

    public long MaxFileBytes { get; init; } = DefaultMaxFileBytes;

    public static DataFormat? FormatOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".json" => DataFormat.Json,
            ".csv" => DataFormat.Csv,
            ".ini" => DataFormat.Ini,
            ".toml" => DataFormat.Toml,
            _ => null,
        };
    }

    public static string ExtensionOf(DataFormat format)
    {
        string extension = string.Empty;

        switch (format)
        {
            case DataFormat.Json:
                extension = ".json";
                break;
            case DataFormat.Csv:
                extension = ".csv";
                break;
            case DataFormat.Ini:
                extension = ".ini";
                break;
            case DataFormat.Toml:
                extension = ".toml";
                break;
        }

        return extension;
    }

    public ValueTask<Result<DataDocument>> LoadAsync(
        string name,
        DataFormat? format = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = DataFilePath.Combine(_directory, name);

        if (Resolve(name, format) is not { } resolved)
        {
            return ValueTask.FromResult(Result<DataDocument>.Failure(UnsupportedFormat(name)));
        }

        if (!DataCodec.IsSupported(resolved))
        {
            return ValueTask.FromResult(Result<DataDocument>.Failure(UnsupportedCodec(resolved)));
        }

        var opened = FileReader.OpenNoFollow(_fileSystem, path);

        if (!opened.TryGetValue(out var reader))
        {
            return ValueTask.FromResult(Result<DataDocument>.Failure(
                ClassifyReadFailure(name, path)));
        }

        using (reader)
        {
            var size = reader.Metadata.Size;

            if (size < 0 || size > MaxFileBytes || size > int.MaxValue)
            {
                return ValueTask.FromResult(Result<DataDocument>.Failure(TooLarge(name)));
            }

            var bytes = new byte[(int)size];
            var offset = 0;

            while (offset < bytes.Length)
            {
                var read = _readChunk(reader.Handle, bytes.AsMemory(offset), offset);

                if (read <= 0)
                {
                    return ValueTask.FromResult(Result<DataDocument>.Failure(Unreadable(name)));
                }

                offset += read;
            }

            return ValueTask.FromResult(DataCodec.Read(resolved, bytes));
        }
    }

    private static CoreError ClassifyReadFailure(string name, string path)
    {
        if (System.IO.Directory.Exists(path))
        {
            return Unreadable(name);
        }

        return File.Exists(path)
            ? Unreadable(name)
            : new CoreError("serialization.missing", $"The data file '{name}' does not exist.");
    }

    private static CoreError Unreadable(string name) =>
        new("serialization.unreadable", $"The data file '{name}' could not be read.");

    public async ValueTask<Result<bool>> SaveAsync(
        string name,
        DataDocument document,
        DataFormat? format = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var path = DataFilePath.Combine(_directory, name);

        if (Resolve(name, format) is not { } resolved)
        {
            return Result<bool>.Failure(UnsupportedFormat(name));
        }

        if (!DataCodec.IsSupported(resolved))
        {
            return Result<bool>.Failure(UnsupportedCodec(resolved));
        }

        var buffer = new ArrayBufferWriter<byte>();
        var serialized = DataCodec.Write(resolved, document, buffer);

        if (serialized.IsFailure)
        {
            return Result<bool>.Failure(serialized.Error);
        }

        try
        {
            _atomicFiles.EnsureDirectory(_directory, ownerOnly: true);

            var created = _atomicFiles.Create(path, new AtomicFileOptions { OwnerOnly = true });

            if (created.TryGetError(out var writerError))
            {
                return Result<bool>.Failure(new CoreError(
                    "serialization.unwritable",
                    $"The data file '{name}' could not be written."));
            }

            using var writer = created.Value;
            await writer.Stream.WriteAsync(buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
            var committed = writer.Commit();

            return committed.IsSuccess
                ? Result<bool>.Success(true)
                : Result<bool>.Failure(committed.Error);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return Result<bool>.Failure(
                new CoreError("serialization.unwritable", $"The data file '{name}' could not be written."));
        }
    }

    public async ValueTask<Result<T>> LoadValueAsync<T>(
        string name,
        JsonTypeInfo<T> typeInfo,
        DataFormat? format = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        var loaded = await LoadAsync(name, format, cancellationToken).ConfigureAwait(false);

        return loaded.IsSuccess
            ? DataDocumentMapper.FromDocument(loaded.Value, typeInfo)
            : Result<T>.Failure(loaded.Error);
    }

    public async ValueTask<Result<bool>> SaveValueAsync<T>(
        string name,
        T value,
        JsonTypeInfo<T> typeInfo,
        DataFormat? format = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (value is null)
        {
            return Result<bool>.Failure(
                new CoreError("serialization.invalid_document", "A null value has no document form and cannot round-trip."));
        }

        var document = DataDocumentMapper.ToDocument(value, typeInfo).Value;

        return await SaveAsync(name, document, format, cancellationToken).ConfigureAwait(false);
    }

    private static DataFormat? Resolve(string name, DataFormat? format) => format ?? FormatOf(name);

    private static CoreError TooLarge(string name) =>
        new("serialization.too_large", $"The data file '{name}' is larger than the maximum size.");

    private static CoreError UnsupportedFormat(string name) =>
        new("serialization.unsupported_format", $"The file '{name}' has no known data format; pass one explicitly.");

    private static CoreError UnsupportedCodec(DataFormat format) =>
        new("serialization.unsupported_format", $"The {format} codec is not implemented yet.");
}
