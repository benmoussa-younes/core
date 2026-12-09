// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using System.Text;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public static class UnixProcessControl
{
    private const int GetDumpable = 3;
    private const int SetDumpable = 4;
    private const int SetName = 15;
    private const int GetName = 16;
    private const int SetNoNewPrivileges = 38;
    private const int GetNoNewPrivileges = 39;
    private const int NameCapacity = 16;
    private const ulong One = 1;

    public static bool TrySetDumpable(bool dumpable, out LinuxErrno error)
    {
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (Interop.Prctl(SetDumpable, dumpable ? One : 0, 0, 0, 0) != 0)
        {
            error = LastError();
            return false;
        }

        return true;
    }

    public static bool TryGetDumpable(out bool dumpable, out LinuxErrno error)
    {
        dumpable = false;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        var value = Interop.Prctl(GetDumpable, 0, 0, 0, 0);

        if (value < 0)
        {
            error = LastError();
            return false;
        }

        dumpable = value != 0;
        return true;
    }

    public static bool TrySetNoNewPrivileges(out LinuxErrno error)
    {
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (Interop.Prctl(SetNoNewPrivileges, One, 0, 0, 0) != 0)
        {
            error = LastError();
            return false;
        }

        return true;
    }

    public static bool TryGetNoNewPrivileges(out bool enabled, out LinuxErrno error)
    {
        enabled = false;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        var value = Interop.Prctl(GetNoNewPrivileges, 0, 0, 0, 0);

        if (value < 0)
        {
            error = LastError();
            return false;
        }

        enabled = value != 0;
        return true;
    }

    public static unsafe bool TrySetName(string name, out LinuxErrno error)
    {
        ArgumentNullException.ThrowIfNull(name);

        var bytes = Encoding.UTF8.GetBytes(name);

        if (bytes.Length >= NameCapacity)
        {
            throw new ArgumentException(
                $"A thread name must be shorter than {NameCapacity} UTF-8 bytes.",
                nameof(name));
        }

        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        byte* buffer = stackalloc byte[NameCapacity];
        new Span<byte>(buffer, NameCapacity).Clear();
        bytes.AsSpan().CopyTo(new Span<byte>(buffer, bytes.Length));

        if (Interop.Prctl(SetName, (ulong)buffer, 0, 0, 0) != 0)
        {
            error = LastError();
            return false;
        }

        return true;
    }

    public static unsafe bool TryGetName(out string name, out LinuxErrno error)
    {
        name = string.Empty;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        byte* buffer = stackalloc byte[NameCapacity];
        new Span<byte>(buffer, NameCapacity).Clear();

        if (Interop.Prctl(GetName, (ulong)buffer, 0, 0, 0) != 0)
        {
            error = LastError();
            return false;
        }

        var length = 0;

        while (length < NameCapacity && buffer[length] != 0)
        {
            length++;
        }

        name = Encoding.UTF8.GetString(new ReadOnlySpan<byte>(buffer, length));
        return true;
    }

    private static LinuxErrno LastError() => (LinuxErrno)System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
}
