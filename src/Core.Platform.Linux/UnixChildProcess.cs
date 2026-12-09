// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixChildProcess : IDisposable
{
    private const int WaitNoHang = 1;

    private readonly int _processId;
    private UnixExitStatus _status;
    private bool _reaped;
    private bool _detached;

    internal UnixChildProcess(int processId)
    {
        _processId = processId;
    }

    public int ProcessId => _processId;

    public bool TryWait(out UnixExitStatus status, out LinuxErrno error)
    {
        if (_reaped)
        {
            status = _status;
            error = LinuxErrno.None;
            return true;
        }

        status = default;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        int result;
        int raw;

        do
        {
            result = Interop.WaitPid(_processId, out raw, WaitNoHang);
        }
        while (result < 0 && Marshal.GetLastPInvokeError() == (int)LinuxErrno.Interrupted);

        if (result == 0)
        {
            return false;
        }

        if (result < 0)
        {
            error = (LinuxErrno)Marshal.GetLastPInvokeError();
            _detached = error == LinuxErrno.NoChild;
            return false;
        }

        _status = Decode(raw);
        _reaped = true;
        status = _status;
        return true;
    }

    public bool TrySignal(int signal, bool wholeGroup, out LinuxErrno error)
    {
        error = LinuxErrno.None;

        if (signal is < 1 or > 64)
        {
            error = LinuxErrno.InvalidArgument;
            return false;
        }

        if (_reaped || _detached)
        {
            error = LinuxErrno.NoSuchProcess;
            return false;
        }

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        var target = wholeGroup ? -_processId : _processId;

        if (Interop.Kill(target, signal) != 0)
        {
            error = (LinuxErrno)Marshal.GetLastPInvokeError();
            return false;
        }

        return true;
    }

    public void Dispose()
    {
    }

    private static UnixExitStatus Decode(int raw)
    {
        var signal = raw & 0x7f;
        return signal == 0
            ? new UnixExitStatus(true, (raw >> 8) & 0xff, 0)
            : new UnixExitStatus(false, 128 + signal, signal);
    }
}
