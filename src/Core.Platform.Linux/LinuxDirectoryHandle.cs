// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Runtime.InteropServices;
using Core.Primitives;
using Core.Results;


namespace Core.Platform.Linux;

public sealed class LinuxDirectoryHandle : IDirectoryHandle
{
    private readonly LinuxFileDescriptor _descriptor;

    private LinuxDirectoryHandle(LinuxFileDescriptor descriptor)
    {
        _descriptor = descriptor;
    }

    public int FileDescriptor =>
        _descriptor.IsClosed
            ? throw new ObjectDisposedException(nameof(LinuxDirectoryHandle))
            : (int)_descriptor.DangerousGetHandle();

    internal bool IsDisposed => _descriptor.IsClosed;

    internal static LinuxDirectoryHandle FromDescriptor(int descriptor)
    {
        return new LinuxDirectoryHandle(new LinuxFileDescriptor(descriptor));
    }

    public static Result<LinuxDirectoryHandle> Open(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var rented = LinuxPathEncoding.Rent(path, out var length);

        try
        {
            if (TryOpen(Interop.AtCurrentWorkingDirectory, rented.AsSpan(0, length), noFollow: false, out var handle))
            {
                return Result<LinuxDirectoryHandle>.Success(handle!);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }

        return Result<LinuxDirectoryHandle>.Failure(
            new CoreError("platform.directory_open_failed", $"Unable to open directory '{PathRedaction.ForMessage(path)}'."));
    }

    public bool TryOpenAt(ReadOnlySpan<byte> nullTerminatedName, bool followSymbolicLinks, out LinuxDirectoryHandle? handle)
    {
        return TryOpen(FileDescriptor, nullTerminatedName, noFollow: !followSymbolicLinks, out handle);
    }

    public bool TryGetStatus(out LinuxFileStatus status)
    {
        return LinuxFileSystem.TryStatDescriptor(FileDescriptor, out status);
    }

    public LinuxDirectoryReader Enumerate()
    {
        return new LinuxDirectoryReader(this);
    }

    public void Dispose()
    {
        _descriptor.Dispose();
    }

    private static unsafe bool TryOpen(int directoryDescriptor, ReadOnlySpan<byte> path, bool noFollow, out LinuxDirectoryHandle? handle)
    {
        handle = null;

        if (path.IsEmpty || !OperatingSystem.IsLinux())
        {
            return false;
        }

        var flags = Interop.OpenReadOnly | Interop.OpenDirectory | Interop.OpenCloseOnExec;

        if (noFollow)
        {
            flags |= Interop.OpenNoFollow;
        }

        fixed (byte* pathPointer = path)
        {
            while (true)
            {
                var descriptor = Interop.OpenAt(directoryDescriptor, pathPointer, flags, 0);

                if (descriptor >= 0)
                {
                    handle = new LinuxDirectoryHandle(new LinuxFileDescriptor(descriptor));
                    return true;
                }

                if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                {
                    return false;
                }
            }
        }
    }

    bool IDirectoryHandle.TryGetStatus(out FileStatus status)
    {
        var stat = TryGetStatus(out var linux);
        status = stat ? ToFileStatus(linux) : default;
        return stat;
    }

    IDirectoryReader IDirectoryHandle.Enumerate() => Enumerate();

    bool IDirectoryHandle.TryOpenDirectory(ReadOnlySpan<byte> name, bool followSymbolicLinks, out IDirectoryHandle? handle)
    {
        var opened = TryOpenAt(name, followSymbolicLinks, out var linux);
        handle = opened ? linux : null;
        return opened;
    }

    bool IDirectoryHandle.TryStatAt(ReadOnlySpan<byte> name, bool followSymbolicLinks, out FileStatus status)
    {
        var stat = LinuxFileSystem.TryStatAt(this, name, followSymbolicLinks, out var linux);
        status = stat ? ToFileStatus(linux) : default;
        return stat;
    }

    private static FileStatus ToFileStatus(LinuxFileStatus status) =>
        new(
            (FileType)(byte)status.Type,
            status.Size,
            status.MtimeNanoseconds,
            status.Device,
            status.Inode,
            status.Mode,
            status.OwnerUserId,
            status.OwnerGroupId);
}
