// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public static class UnixProcessLimits
{
    private const int LimitSize = 16;

    public static unsafe bool TryGet(UnixResource resource, out UnixResourceLimit limit, out LinuxErrno error)
    {
        limit = default;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        byte* buffer = stackalloc byte[LimitSize];

        if (Interop.GetRLimit((int)resource, buffer) != 0)
        {
            error = (LinuxErrno)System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
            return false;
        }

        limit = new UnixResourceLimit(
            BitConverter.ToUInt64(new ReadOnlySpan<byte>(buffer, 8)),
            BitConverter.ToUInt64(new ReadOnlySpan<byte>(buffer + 8, 8)));
        return true;
    }

    public static unsafe bool TrySet(UnixResource resource, UnixResourceLimit limit, out LinuxErrno error)
    {
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        byte* buffer = stackalloc byte[LimitSize];
        BitConverter.TryWriteBytes(new Span<byte>(buffer, 8), limit.Soft);
        BitConverter.TryWriteBytes(new Span<byte>(buffer + 8, 8), limit.Hard);

        if (Interop.SetRLimit((int)resource, buffer) != 0)
        {
            error = (LinuxErrno)System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
            return false;
        }

        return true;
    }
}
