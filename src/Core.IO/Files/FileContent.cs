// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;
using Microsoft.Win32.SafeHandles;
using Core.Results;


namespace Core.IO.Files;

public static class FileContent
{
    public static Result<FileMetadata> Read(IFileSystem fileSystem, string path, byte[] readBuffer, ByteSpanSink sink)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(readBuffer);
        ArgumentNullException.ThrowIfNull(sink);

        if (readBuffer.Length == 0)
        {
            throw new ArgumentException("The read buffer must not be empty.", nameof(readBuffer));
        }

        var opened = FileReader.Open(fileSystem, path, FileIdentity.Unknown);

        if (opened.IsFailure)
        {
            return Result<FileMetadata>.Failure(opened.Error);
        }

        using var reader = opened.Value;
        var metadata = reader.Metadata;

        if (metadata.Size == 0)
        {
            return Result<FileMetadata>.Success(metadata);
        }

        return Stream<OperatingSystemFileChunkReader>(path, reader, readBuffer, sink, metadata);
    }

    public static Result<FileMetadata> Read(
        IFileSystem fileSystem,
        string path,
        byte[] readBuffer,
        ByteSpanSink sink,
        in FileIdentity expected)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(readBuffer);
        ArgumentNullException.ThrowIfNull(sink);

        if (readBuffer.Length == 0)
        {
            throw new ArgumentException("The read buffer must not be empty.", nameof(readBuffer));
        }

        var opened = FileReader.Open(fileSystem, path, expected);

        if (opened.IsFailure)
        {
            return Result<FileMetadata>.Failure(opened.Error);
        }

        using var reader = opened.Value;
        var metadata = reader.Metadata;

        if (metadata.Size == 0)
        {
            return Result<FileMetadata>.Success(metadata);
        }

        return Stream<OperatingSystemFileChunkReader>(path, reader, readBuffer, sink, metadata);
    }

    internal static Result<FileMetadata> Read<TChunkReader>(
        IFileSystem fileSystem,
        string path,
        byte[] readBuffer,
        ByteSpanSink sink,
        in FileStatus status)
        where TChunkReader : IFileChunkReader
    {
        var metadata = new FileMetadata(status.Size, status.MtimeNanoseconds, status.Device, status.Inode, status.Type);

        if (status.Type == FileType.Directory)
        {
            return Result<FileMetadata>.Failure(
                new CoreError("io.unreadable", $"Unable to read '{path}'."));
        }

        if (status.Size == 0)
        {
            return Result<FileMetadata>.Success(metadata);
        }

        var opened = FileReader.Open(fileSystem, path, status);

        if (opened.IsFailure)
        {
            return Result<FileMetadata>.Failure(opened.Error);
        }

        using var reader = opened.Value;

        return Stream<TChunkReader>(path, reader, readBuffer, sink, metadata);
    }


    private static Result<FileMetadata> Stream<TChunkReader>(
        string path,
        FileReader reader,
        byte[] readBuffer,
        ByteSpanSink sink,
        FileMetadata metadata)
        where TChunkReader : IFileChunkReader
    {
        long offset = 0;

        while (offset < metadata.Size)
        {
            var count = (int)Math.Min(readBuffer.Length, metadata.Size - offset);
            int read;

            try
            {
                read = TChunkReader.Read(reader.Handle, readBuffer.AsSpan(0, count), offset);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return Result<FileMetadata>.Failure(
                    new CoreError("io.unreadable", $"Unable to read '{path}'."));
            }

            if (read < count)
            {
                return Result<FileMetadata>.Failure(
                    new CoreError("io.unreadable", $"Unable to read '{path}'."));
            }

            sink(readBuffer.AsSpan(0, read));
            offset += read;
        }

        return Result<FileMetadata>.Success(metadata);
    }
}

internal interface IFileChunkReader
{
    static abstract int Read(SafeFileHandle handle, Span<byte> buffer, long offset);
}

internal readonly struct OperatingSystemFileChunkReader : IFileChunkReader
{
    public static int Read(SafeFileHandle handle, Span<byte> buffer, long offset)
    {
        return RandomAccess.Read(handle, buffer, offset);
    }
}
