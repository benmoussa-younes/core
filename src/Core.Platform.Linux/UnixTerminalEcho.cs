// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using Core.Results;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixTerminalEcho : IDisposable
{
    private const uint EchoFlag = 0x8;

    private readonly int _descriptor;
    private readonly byte[] _original;
    private bool _disposed;

    private UnixTerminalEcho(int descriptor, byte[] original)
    {
        _descriptor = descriptor;
        _original = original;
    }

    public static unsafe Result<UnixTerminalEcho> Disable(int descriptor)
    {
        if (!OperatingSystem.IsLinux())
        {
            return Result<UnixTerminalEcho>.Failure(
                new CoreError(CoreErrorCodes.UnixTerminalFailed, "termios is only available on Linux."));
        }

        var original = new byte[Termios.Size];

        if (!Termios.TryRead(descriptor, original, out var readError))
        {
            return Failure("tcgetattr", (int)readError);
        }

        var modified = (byte[])original.Clone();
        var flags = BitConverter.ToUInt32(modified, Termios.LocalFlagsOffset);
        BitConverter.TryWriteBytes(modified.AsSpan(Termios.LocalFlagsOffset, 4), flags & ~EchoFlag);

        if (!Termios.TryWrite(descriptor, modified, out var writeError))
        {
            return Failure("tcsetattr", (int)writeError);
        }

        return Result<UnixTerminalEcho>.Success(new UnixTerminalEcho(descriptor, original));
    }

    public static unsafe bool TryGetEcho(int descriptor, out bool enabled, out LinuxErrno error)
    {
        enabled = false;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        var attributes = new byte[Termios.Size];

        if (!Termios.TryRead(descriptor, attributes, out error))
        {
            return false;
        }

        enabled = (BitConverter.ToUInt32(attributes, Termios.LocalFlagsOffset) & EchoFlag) != 0;
        return true;
    }

    public unsafe void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _ = Termios.TryWrite(_descriptor, _original, out _);
    }

    private static Result<UnixTerminalEcho> Failure(string call, int errno)
    {
        return Result<UnixTerminalEcho>.Failure(
            new CoreError(CoreErrorCodes.UnixTerminalFailed, $"{call} failed: {(LinuxErrno)errno}."));
    }
}
