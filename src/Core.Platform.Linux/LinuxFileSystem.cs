// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;


namespace Core.Platform.Linux;

public static class LinuxFileSystem
{
    private const int FileStatusFlagsCommand = 3;

    private static readonly byte[] EmptyPath = [0];
    private static int _statxAvailable = 1;

    public static LinuxErrno LastError => (LinuxErrno)Marshal.GetLastPInvokeError();

    internal static bool StatxAvailable => Volatile.Read(ref _statxAvailable) != 0;

    public static bool TryStat(string path, out LinuxFileStatus status)
    {
        status = default;
        return OperatingSystem.IsLinux() && TryStatEncoded(path, out status);
    }

    internal static bool TryStatWithFallback(string path, out LinuxFileStatus status)
    {
        status = default;
        return OperatingSystem.IsLinux() && TryStatEncoded(path, statxAvailable: false, out status);
    }

    public static bool TryStat(ReadOnlySpan<byte> nullTerminatedPath, out LinuxFileStatus status)
    {
        status = default;
        return OperatingSystem.IsLinux() && Stat(Interop.AtCurrentWorkingDirectory, nullTerminatedPath, 0, out status);
    }

    public static bool TryStatAt(
        LinuxDirectoryHandle directory,
        ReadOnlySpan<byte> nullTerminatedName,
        bool followSymbolicLinks,
        out LinuxFileStatus status)
    {
        ArgumentNullException.ThrowIfNull(directory);

        status = default;
        var flags = followSymbolicLinks ? 0 : Interop.AtSymbolicLinkNoFollow;
        return OperatingSystem.IsLinux() && Stat(directory.FileDescriptor, nullTerminatedName, flags, out status);
    }

    public static bool TryOpenReadNoBlock(string path, out SafeFileHandle? handle)
    {
        ArgumentNullException.ThrowIfNull(path);

        handle = null;

        return OperatingSystem.IsLinux() && TryOpenReadNoBlockCore(path, noFollow: false, out handle);
    }

    internal static bool TryOpenReadNoBlockNoFollow(string path, out SafeFileHandle? handle)
    {
        ArgumentNullException.ThrowIfNull(path);

        handle = null;

        return OperatingSystem.IsLinux() && TryOpenReadNoBlockCore(path, noFollow: true, out handle);
    }

    private static unsafe bool TryOpenReadNoBlockCore(string path, bool noFollow, out SafeFileHandle? handle)
    {
        handle = null;

        var rented = RentNullTerminatedPath(path, out _);

        try
        {
            var flags = Interop.OpenReadOnly | Interop.OpenNonBlock | Interop.OpenCloseOnExec;

            if (noFollow)
            {
                flags |= Interop.OpenNoFollow;
            }

            fixed (byte* pointer = rented)
            {
                while (true)
                {
                    var descriptor = Interop.OpenAt(Interop.AtCurrentWorkingDirectory, pointer, flags, 0);

                    if (descriptor >= 0)
                    {
                        if (!TryStatDescriptor(descriptor, out var status) ||
                            status.Type != LinuxFileType.RegularFile)
                        {
                            _ = Interop.Close(descriptor);
                            return false;
                        }

                        handle = new SafeFileHandle((IntPtr)descriptor, ownsHandle: true);
                        return true;
                    }

                    if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                    {
                        return false;
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    internal static bool TryOpenAppendNoFollow(string path, UnixFileMode mode, out SafeFileHandle? handle)
    {
        ArgumentNullException.ThrowIfNull(path);

        handle = null;

        return OperatingSystem.IsLinux() && TryOpenAppendNoFollowCore(path, mode, out handle);
    }

    private static unsafe bool TryOpenAppendNoFollowCore(string path, UnixFileMode mode, out SafeFileHandle? handle)
    {
        handle = null;

        var rented = RentNullTerminatedPath(path, out _);

        try
        {
            var flags = Interop.OpenWriteOnly |
                Interop.OpenCreate |
                Interop.OpenAppend |
                Interop.OpenNonBlock |
                Interop.OpenNoFollow |
                Interop.OpenCloseOnExec;

            fixed (byte* pointer = rented)
            {
                while (true)
                {
                    var descriptor = Interop.OpenAt(
                        Interop.AtCurrentWorkingDirectory,
                        pointer,
                        flags,
                        (uint)mode);

                    if (descriptor >= 0)
                    {
                        if (!TryStatDescriptor(descriptor, out var status) ||
                            status.Type != LinuxFileType.RegularFile)
                        {
                            _ = Interop.Close(descriptor);
                            return false;
                        }

                        handle = new SafeFileHandle((IntPtr)descriptor, ownsHandle: true);
                        return true;
                    }

                    if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                    {
                        return false;
                    }
                }
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    public static bool TryStatDescriptor(int descriptor, out LinuxFileStatus status)
    {
        status = default;
        return OperatingSystem.IsLinux() && TryFStat(descriptor, out status);
    }

    public static bool TryAccess(string path, LinuxAccessMode mode)
    {
        return OperatingSystem.IsLinux() && TryAccessEncoded(path, mode);
    }

    public static bool TryAccess(ReadOnlySpan<byte> nullTerminatedPath, LinuxAccessMode mode)
    {
        return OperatingSystem.IsLinux() && Access(nullTerminatedPath, mode);
    }

    public static bool TryOpen(string path, out int descriptor)
    {
        ArgumentNullException.ThrowIfNull(path);

        descriptor = -1;
        return OperatingSystem.IsLinux() && TryOpenEncoded(path, out descriptor);
    }

    public static bool TryGetFileStatusFlags(int descriptor, out int flags)
    {
        flags = 0;

        while (true)
        {
            var result = OperatingSystem.IsLinux()
                ? Interop.Fcntl(descriptor, FileStatusFlagsCommand, 0)
                : -1;

            if (result >= 0)
            {
                flags = result;
                return true;
            }

            if (!OperatingSystem.IsLinux() || Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
            {
                return false;
            }
        }
    }

    public static int TryReadAt(int descriptor, Span<byte> buffer, long offset)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        return OperatingSystem.IsLinux() ? ReadAt(descriptor, buffer, offset) : -1;
    }

    public static bool TryAdvise(int descriptor, long offset, long length, LinuxFileAdvice advice) =>
        OperatingSystem.IsLinux() && Advise(descriptor, offset, length, advice);

    private static bool Advise(int descriptor, long offset, long length, LinuxFileAdvice advice)
    {
        while (true)
        {
            var result = Interop.PosixFAdvise(descriptor, offset, length, (int)advice);

            if (result == 0)
            {
                Marshal.SetLastPInvokeError(0);
                return true;
            }

            if (result != (int)LinuxErrno.Interrupted)
            {
                Marshal.SetLastPInvokeError(result);
                return false;
            }
        }
    }

    public static int TryWrite(int descriptor, ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        return OperatingSystem.IsLinux() ? Write(descriptor, buffer) : -1;
    }

    public static bool TrySyncDirectory(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var rented = RentNullTerminatedPath(path, out var length);

        try
        {
            return OperatingSystem.IsLinux() && SyncDirectory(rented.AsSpan(0, length));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    internal static bool TrySyncDescriptor(int descriptor)
    {
        while (true)
        {
            if (Interop.FSync(descriptor) == 0)
            {
                return true;
            }

            if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
            {
                return false;
            }
        }
    }

    private static unsafe bool SyncDirectory(ReadOnlySpan<byte> nullTerminatedPath)
    {
        fixed (byte* path = nullTerminatedPath)
        {
            var descriptor = Interop.OpenAt(
                Interop.AtCurrentWorkingDirectory,
                path,
                Interop.OpenReadOnly | Interop.OpenDirectory | Interop.OpenCloseOnExec,
                0);

            if (descriptor < 0)
            {
                return false;
            }

            try
            {
                return TrySyncDescriptor(descriptor);
            }
            finally
            {
                _ = Interop.Close(descriptor);
            }
        }
    }

    private static bool TryStatEncoded(string path, out LinuxFileStatus status)
    {
        return TryStatEncoded(path, statxAvailable: Volatile.Read(ref _statxAvailable) != 0, out status);
    }

    private static bool TryStatEncoded(string path, bool statxAvailable, out LinuxFileStatus status)
    {
        var rented = RentNullTerminatedPath(path, out var length);

        try
        {
            return Stat(Interop.AtCurrentWorkingDirectory, rented.AsSpan(0, length), 0, statxAvailable, out status);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static bool TryAccessEncoded(string path, LinuxAccessMode mode)
    {
        var rented = RentNullTerminatedPath(path, out var length);

        try
        {
            return Access(rented.AsSpan(0, length), mode);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static bool TryOpenEncoded(string path, out int descriptor)
    {
        descriptor = -1;
        var rented = RentNullTerminatedPath(path, out var length);

        try
        {
            return Open(rented.AsSpan(0, length), out descriptor);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static byte[] RentNullTerminatedPath(string path, out int length) =>
        LinuxPathEncoding.Rent(path, out length);

    private static unsafe bool Open(ReadOnlySpan<byte> nullTerminatedPath, out int descriptor)
    {
        descriptor = -1;

        fixed (byte* pathPointer = nullTerminatedPath)
        {
            while (true)
            {
                var result = Interop.OpenAt(
                    Interop.AtCurrentWorkingDirectory,
                    pathPointer,
                    Interop.OpenReadOnly | Interop.OpenCloseOnExec,
                    0);

                if (result >= 0)
                {
                    descriptor = result;
                    return true;
                }

                if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                {
                    return false;
                }
            }
        }
    }

    private static unsafe bool Access(ReadOnlySpan<byte> nullTerminatedPath, LinuxAccessMode mode)
    {
        fixed (byte* path = nullTerminatedPath)
        {
            while (true)
            {
                if (Interop.FAccessAt(Interop.AtCurrentWorkingDirectory, path, (int)mode, 0) == 0)
                {
                    return true;
                }

                if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                {
                    return false;
                }
            }
        }
    }

    private static unsafe int ReadAt(int descriptor, Span<byte> buffer, long offset)
    {
        fixed (byte* destination = buffer)
        {
            while (true)
            {
                var read = Interop.PRead64(descriptor, destination, (nuint)buffer.Length, offset);

                if (read >= 0)
                {
                    return (int)read;
                }

                if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                {
                    return -1;
                }
            }
        }
    }

    private static unsafe int Write(int descriptor, ReadOnlySpan<byte> buffer)
    {
        fixed (byte* source = buffer)
        {
            while (true)
            {
                var written = Interop.Write(descriptor, source, (nuint)buffer.Length);

                if (written >= 0)
                {
                    return (int)written;
                }

                if (Marshal.GetLastPInvokeError() != (int)LinuxErrno.Interrupted)
                {
                    return -1;
                }
            }
        }
    }

    private static bool Stat(int directoryDescriptor, ReadOnlySpan<byte> nullTerminatedPath, int flags, out LinuxFileStatus status)
    {
        return Stat(
            directoryDescriptor,
            nullTerminatedPath,
            flags,
            statxAvailable: Volatile.Read(ref _statxAvailable) != 0,
            out status);
    }

    internal static bool Stat(int directoryDescriptor, ReadOnlySpan<byte> nullTerminatedPath, int flags, bool statxAvailable, out LinuxFileStatus status)
    {
        status = default;

        if (statxAvailable)
        {
            var error = TryStatx(directoryDescriptor, nullTerminatedPath, flags, out status);

            if (error == 0)
            {
                return true;
            }

            var notImplemented = error == (int)LinuxErrno.FunctionNotImplemented;
            Volatile.Write(ref _statxAvailable, notImplemented ? 0 : 1);

            if (!notImplemented)
            {
                status = default;
                return false;
            }
        }

        return TryFStatAt(directoryDescriptor, nullTerminatedPath, flags, out status);
    }

    private static unsafe int TryStatx(int directoryDescriptor, ReadOnlySpan<byte> path, int flags, out LinuxFileStatus status)
    {
        Span<byte> raw = stackalloc byte[LinuxStatLayout.StatxSize];

        fixed (byte* pathPointer = path)
        {
            fixed (byte* statusPointer = raw)
            {
                if (Interop.Statx(directoryDescriptor, pathPointer, flags, Interop.StatxBasicStats, statusPointer) != 0)
                {
                    status = default;
                    return Marshal.GetLastPInvokeError();
                }

                if (!LinuxStatLayout.TryParseStatx(new ReadOnlySpan<byte>(statusPointer, LinuxStatLayout.StatxSize), out status))
                {
                    Marshal.SetLastPInvokeError((int)LinuxErrno.Overflow);
                    return (int)LinuxErrno.Overflow;
                }

                return 0;
            }
        }
    }

    private static unsafe bool TryFStat(int descriptor, out LinuxFileStatus status)
    {
        Span<byte> raw = stackalloc byte[LinuxStatLayout.StatBufferSize];

        fixed (byte* statusPointer = raw)
        {
            if (Interop.FStat(descriptor, statusPointer) != 0)
            {
                status = default;
                return false;
            }

            return LinuxStatLayout.TryParseStat(
                new ReadOnlySpan<byte>(statusPointer, LinuxStatLayout.StatBufferSize),
                RuntimeInformation.ProcessArchitecture,
                out status);
        }
    }

    private static unsafe bool TryFStatAt(int directoryDescriptor, ReadOnlySpan<byte> path, int flags, out LinuxFileStatus status)
    {
        Span<byte> raw = stackalloc byte[LinuxStatLayout.StatBufferSize];

        fixed (byte* pathPointer = path)
        {
            fixed (byte* statusPointer = raw)
            {
                if (Interop.FStatAt(directoryDescriptor, pathPointer, statusPointer, flags) != 0)
                {
                    status = default;
                    return false;
                }

                return LinuxStatLayout.TryParseStat(
                    new ReadOnlySpan<byte>(statusPointer, LinuxStatLayout.StatBufferSize),
                    RuntimeInformation.ProcessArchitecture,
                    out status);
            }
        }
    }
}
