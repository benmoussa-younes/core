// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Core.Results;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixPseudoTerminal : IDisposable
{
    private const int SlaveNameBuffer = 128;
    private const int WindowSizeValues = 4;

    private readonly LinuxFileDescriptor _master;
    private readonly string _slavePath;

    private UnixPseudoTerminal(LinuxFileDescriptor master, string slavePath)
    {
        _master = master;
        _slavePath = slavePath;
    }

    public int MasterDescriptor => Descriptor();

    public string SlavePath => _slavePath;

    internal bool IsDisposed => _master.IsClosed;

    internal LinuxFileDescriptor MasterHandle => _master;

    public static unsafe Result<UnixPseudoTerminal> Create()
    {
        if (!OperatingSystem.IsLinux())
        {
            return Failure("posix_openpt", (int)LinuxErrno.FunctionNotImplemented);
        }

        var master = Interop.PosixOpenPt(
            Interop.OpenReadWrite | Interop.OpenNoControlTerminal | Interop.OpenCloseOnExec);

        if (master < 0)
        {
            return Failure("posix_openpt", Marshal.GetLastPInvokeError());
        }

        var handle = new LinuxFileDescriptor(master);

        if (Interop.GrantPt(master) != 0)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            return Failure("grantpt", error);
        }

        if (Interop.UnlockPt(master) != 0)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            return Failure("unlockpt", error);
        }

        var buffer = stackalloc byte[SlaveNameBuffer];

        if (Interop.PtsNameR(master, buffer, SlaveNameBuffer) != 0)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            return Failure("ptsname_r", error);
        }

        return Result<UnixPseudoTerminal>.Success(
            new UnixPseudoTerminal(handle, Marshal.PtrToStringUTF8((IntPtr)buffer)!));
    }

    public unsafe bool TryGetSize(out UnixTerminalSize size, out LinuxErrno error)
    {
        size = default;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        Span<ushort> values = stackalloc ushort[WindowSizeValues];

        if (!_master.TryAddRef())
        {
            error = LinuxErrno.BadFileDescriptor;
            return false;
        }

        try
        {
            fixed (ushort* pointer = values)
            {
                if (Interop.Ioctl((int)_master.DangerousGetHandle(), Interop.TerminalGetWindowSize, pointer) != 0)
                {
                    error = (LinuxErrno)Marshal.GetLastPInvokeError();
                    return false;
                }
            }
        }
        finally
        {
            _master.DangerousRelease();
        }

        size = new UnixTerminalSize(values[0], values[1], values[2], values[3]);
        return true;
    }

    public unsafe bool TrySetSize(UnixTerminalSize size, out LinuxErrno error)
    {
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (_master.IsClosed)
        {
            error = LinuxErrno.BadFileDescriptor;
            return false;
        }

        Span<ushort> values =
        [
            size.Rows,
            size.Columns,
            size.XPixels,
            size.YPixels,
        ];

        if (!_master.TryAddRef())
        {
            error = LinuxErrno.BadFileDescriptor;
            return false;
        }

        try
        {
            fixed (ushort* pointer = values)
            {
                if (Interop.Ioctl((int)_master.DangerousGetHandle(), Interop.TerminalSetWindowSize, pointer) != 0)
                {
                    error = (LinuxErrno)Marshal.GetLastPInvokeError();
                    return false;
                }
            }
        }
        finally
        {
            _master.DangerousRelease();
        }

        return true;
    }

    public void Dispose()
    {
        _master.Dispose();
    }

    private int Descriptor()
    {
        ObjectDisposedException.ThrowIf(_master.IsClosed, this);
        return (int)_master.DangerousGetHandle();
    }

    private static Result<UnixPseudoTerminal> Failure(string call, int errno)
    {
        return Result<UnixPseudoTerminal>.Failure(
            new CoreError(CoreErrorCodes.UnixTerminalFailed, $"{call} failed: {(LinuxErrno)errno}."));
    }
}
