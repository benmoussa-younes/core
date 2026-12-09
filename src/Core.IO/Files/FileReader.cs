// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;
using Core.Primitives;
using Microsoft.Win32.SafeHandles;
using Core.Results;


namespace Core.IO.Files;

public sealed class FileReader : IDisposable
{
    private readonly SafeFileHandle _handle;

    private FileReader(SafeFileHandle handle, FileMetadata metadata)
    {
        _handle = handle;
        Metadata = metadata;
    }

    public FileMetadata Metadata { get; }

    public SafeFileHandle Handle => _handle;

    public static Result<FileReader> Open(IFileSystem fileSystem, string path) =>
        Open(fileSystem, path, FileIdentity.Unknown);

    public static Result<FileReader> Open(IFileSystem fileSystem, string path, in FileIdentity expected)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        return OpenCore(fileSystem, path, expected, noFollow: false);
    }

    public static Result<FileReader> OpenNoFollow(IFileSystem fileSystem, string path) =>
        OpenCore(fileSystem, path, FileIdentity.Unknown, noFollow: true);

    private static Result<FileReader> OpenCore(IFileSystem fileSystem, string path, in FileIdentity expected, bool noFollow)
    {
        SafeFileHandle? handle;
        var opened = fileSystem.TryOpenRead(path, noFollow, out handle);

        if (!opened || handle is null)
        {
            return Unreadable(path);
        }

        var verified = fileSystem.TryStatDescriptor(handle, out var status)
            && status.Type == FileType.RegularFile
            && (!expected.IsKnown || (status.Device == expected.Device && status.Inode == expected.Inode));

        if (!verified)
        {
            handle.Dispose();
            return Unreadable(path);
        }

        var metadata = new FileMetadata(status.Size, status.MtimeNanoseconds, status.Device, status.Inode, status.Type);

        return Result<FileReader>.Success(new FileReader(handle, metadata));
    }

    public void Dispose()
    {
        _handle.Dispose();
    }

    internal static Result<FileReader> Open(IFileSystem fileSystem, string path, in FileStatus status)
    {
        try
        {
            var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.SequentialScan);
            var metadata = new FileMetadata(status.Size, status.MtimeNanoseconds, status.Device, status.Inode, status.Type);

            return Result<FileReader>.Success(new FileReader(handle, metadata));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Unreadable(path);
        }
    }


    private static Result<FileReader> Unreadable(string path)
    {
        return Result<FileReader>.Failure(new CoreError(
            "io.unreadable",
            $"Unable to read '{PathRedaction.ForMessage(path)}'."));
    }
}
