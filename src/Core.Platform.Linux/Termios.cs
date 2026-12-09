// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;

namespace Core.Platform.Linux;

internal static class Termios
{
    internal const int Size = 60;
    internal const int InputFlagsOffset = 0;
    internal const int OutputFlagsOffset = 4;
    internal const int ControlFlagsOffset = 8;
    internal const int LocalFlagsOffset = 12;
    internal const int ControlCharactersOffset = 17;
    internal const int FlushOnSet = 2;

    internal static unsafe bool TryRead(int descriptor, Span<byte> attributes, out LinuxErrno error)
    {
        fixed (byte* pointer = attributes)
        {
            if (Interop.TcGetAttr(descriptor, pointer) != 0)
            {
                error = (LinuxErrno)Marshal.GetLastPInvokeError();
                return false;
            }
        }

        error = LinuxErrno.None;
        return true;
    }

    internal static unsafe bool TryWrite(int descriptor, ReadOnlySpan<byte> attributes, out LinuxErrno error)
    {
        fixed (byte* pointer = attributes)
        {
            if (Interop.TcSetAttr(descriptor, FlushOnSet, pointer) != 0)
            {
                error = (LinuxErrno)Marshal.GetLastPInvokeError();
                return false;
            }
        }

        error = LinuxErrno.None;
        return true;
    }
}
