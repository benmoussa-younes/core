// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using Core.Results;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixTerminalRawMode : IDisposable
{
    private const int MinimumOffset = 6;
    private const int TimeoutOffset = 5;
    private const uint IgnoreBreak = 0x1;
    private const uint BreakInterrupt = 0x2;
    private const uint MarkParity = 0x8;
    private const uint StripEighthBit = 0x20;
    private const uint MapNewlineToCarriageReturn = 0x40;
    private const uint IgnoreCarriageReturn = 0x80;
    private const uint MapCarriageReturnToNewline = 0x100;
    private const uint EnableOutputFlowControl = 0x400;
    private const uint PostProcessOutput = 0x1;
    private const uint EnableSignals = 0x1;
    private const uint CanonicalMode = 0x2;
    private const uint Echo = 0x8;
    private const uint EchoNewline = 0x40;
    private const uint ExtendedInput = 0x8000;
    private const uint CharacterSizeMask = 0x30;
    private const uint ParityEnable = 0x100;
    private const uint CharacterSizeEight = 0x30;

    private readonly int _descriptor;
    private readonly byte[] _original;
    private bool _disposed;

    private UnixTerminalRawMode(int descriptor, byte[] original)
    {
        _descriptor = descriptor;
        _original = original;
    }

    public static unsafe Result<UnixTerminalRawMode> Enable(int descriptor)
    {
        if (!OperatingSystem.IsLinux())
        {
            return Failure("termios", (int)LinuxErrno.FunctionNotImplemented);
        }

        var original = new byte[Termios.Size];

        if (!Termios.TryRead(descriptor, original, out var readError))
        {
            return Failure("tcgetattr", (int)readError);
        }

        var modified = (byte[])original.Clone();
        var input = BitConverter.ToUInt32(modified, Termios.InputFlagsOffset) &
            ~(IgnoreBreak | BreakInterrupt | MarkParity | StripEighthBit | MapNewlineToCarriageReturn |
                IgnoreCarriageReturn | MapCarriageReturnToNewline | EnableOutputFlowControl);
        var output = BitConverter.ToUInt32(modified, Termios.OutputFlagsOffset) & ~PostProcessOutput;
        var control = (BitConverter.ToUInt32(modified, Termios.ControlFlagsOffset) &
            ~(CharacterSizeMask | ParityEnable)) | CharacterSizeEight;
        var local = BitConverter.ToUInt32(modified, Termios.LocalFlagsOffset) &
            ~(EnableSignals | CanonicalMode | Echo | EchoNewline | ExtendedInput);

        BitConverter.TryWriteBytes(modified.AsSpan(Termios.InputFlagsOffset, 4), input);
        BitConverter.TryWriteBytes(modified.AsSpan(Termios.OutputFlagsOffset, 4), output);
        BitConverter.TryWriteBytes(modified.AsSpan(Termios.ControlFlagsOffset, 4), control);
        BitConverter.TryWriteBytes(modified.AsSpan(Termios.LocalFlagsOffset, 4), local);
        modified[Termios.ControlCharactersOffset + MinimumOffset] = 1;
        modified[Termios.ControlCharactersOffset + TimeoutOffset] = 0;

        if (!Termios.TryWrite(descriptor, modified, out var writeError))
        {
            _ = Termios.TryWrite(descriptor, original, out _);
            return Failure("tcsetattr", (int)writeError);
        }

        return Result<UnixTerminalRawMode>.Success(new UnixTerminalRawMode(descriptor, original));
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

    private static Result<UnixTerminalRawMode> Failure(string call, int errno)
    {
        return Result<UnixTerminalRawMode>.Failure(
            new CoreError(CoreErrorCodes.UnixTerminalFailed, $"{call} failed: {(LinuxErrno)errno}."));
    }
}
