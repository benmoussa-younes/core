// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Core.Platform;

namespace Core.Mvp.Services;

public sealed class JsonSettingsStore<T>
    where T : class
{
    private readonly string _path;
    private readonly JsonTypeInfo<T> _typeInfo;
    private readonly IAtomicFileWriterFactory _atomicFiles;
    private readonly IFileSystem _fileSystem;

    public const long MaxFileBytes = 16 * 1024 * 1024;

    public JsonSettingsStore(
        string path,
        JsonTypeInfo<T> typeInfo,
        IAtomicFileWriterFactory atomicFiles,
        IFileSystem fileSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (path.Contains('\0'))
        {
            throw new ArgumentException("A settings path cannot contain a NUL character.", nameof(path));
        }

        ArgumentNullException.ThrowIfNull(typeInfo);
        ArgumentNullException.ThrowIfNull(atomicFiles);
        ArgumentNullException.ThrowIfNull(fileSystem);

        _path = path;
        _typeInfo = typeInfo;
        _atomicFiles = atomicFiles;
        _fileSystem = fileSystem;
    }

    public string Path => _path;

    public T? Load()
    {
        if (!_fileSystem.TryStat(_path, out var status) ||
            status.Type != FileType.RegularFile ||
            status.Size < 0 ||
            status.Size > MaxFileBytes)
        {
            return null;
        }

        if (!_fileSystem.TryOpenRead(_path, noFollow: true, out var handle) || handle is null)
        {
            return null;
        }

        using (handle)
        {
            try
            {
                if (!_fileSystem.TryStatDescriptor(handle, out status) ||
                    status.Type != FileType.RegularFile ||
                    status.Size < 0 ||
                    status.Size > MaxFileBytes)
                {
                    return null;
                }

                var bytes = new byte[(int)status.Size];
                var offset = 0;

                while (offset < bytes.Length)
                {
                    var read = RandomAccess.Read(handle, bytes.AsSpan(offset), offset);

                    if (read <= 0)
                    {
                        return null;
                    }

                    offset += read;
                }

                return JsonSerializer.Deserialize(bytes, _typeInfo);
            }
            catch (Exception exception) when (
                exception is JsonException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return null;
            }
        }
    }

    public void Save(T settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (System.IO.Path.GetDirectoryName(_path) is { Length: > 0 } directory)
        {
            _atomicFiles.EnsureDirectory(directory, ownerOnly: true);
        }

        var created = _atomicFiles.Create(_path, new AtomicFileOptions { OwnerOnly = true });

        if (created.TryGetError(out var error))
        {
            throw new IOException(error.Message);
        }

        using var writer = created.Value;
        JsonSerializer.Serialize(writer.Stream, settings, _typeInfo);
        var committed = writer.Commit();

        if (committed.IsFailure)
        {
            throw new IOException(committed.Error.Message);
        }
    }

    public void Clear()
    {
        try
        {
            if (!_fileSystem.TryStat(_path, out var status) ||
                status.Type != FileType.RegularFile)
            {
                return;
            }

            if ((File.GetAttributes(_path) & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }

            File.Delete(_path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
