// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Core.Results;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixPipe : IDisposable
{
    private LinuxFileDescriptor? _read;
    private LinuxFileDescriptor? _write;

    private UnixPipe(int read, int write)
    {
        _read = new LinuxFileDescriptor(read);

        try
        {
            _write = new LinuxFileDescriptor(write);
        }
        catch
        {
            _read.Dispose();
            _read = null;
            _ = Interop.Close(write);
            throw;
        }
    }

    public int ReadDescriptor => Descriptor(_read);

    public int WriteDescriptor => Descriptor(_write);

    public static unsafe Result<UnixPipe> Create()
    {
        if (!OperatingSystem.IsLinux())
        {
            return Result<UnixPipe>.Failure(
                new CoreError(CoreErrorCodes.UnixPipeFailed, "pipe2 is only available on Linux."));
        }

        Span<int> descriptors = stackalloc int[2];

        fixed (int* pointer = descriptors)
        {
            if (Interop.Pipe2(pointer, Interop.OpenCloseOnExec) != 0)
            {
                var error = (LinuxErrno)Marshal.GetLastPInvokeError();
                return Result<UnixPipe>.Failure(
                    new CoreError(CoreErrorCodes.UnixPipeFailed, $"pipe2 failed: {error}."));
            }
        }

        return Result<UnixPipe>.Success(new UnixPipe(descriptors[0], descriptors[1]));
    }

    public unsafe bool TryWriteAll(ReadOnlySpan<byte> data, out int written, out LinuxErrno error)
    {
        written = 0;
        error = LinuxErrno.None;
        var write = _write ?? throw new ObjectDisposedException(nameof(UnixPipe));
        var added = false;
        write.DangerousAddRef(ref added);

        try
        {
            var descriptor = (int)write.DangerousGetHandle();
            var offset = 0;

            fixed (byte* pointer = data)
            {
                while (offset < data.Length)
                {
                    var result = Interop.Write(descriptor, pointer + offset, (nuint)(data.Length - offset));

                    if (result < 0)
                    {
                        var errno = (LinuxErrno)Marshal.GetLastPInvokeError();

                        if (errno == LinuxErrno.Interrupted)
                        {
                            continue;
                        }

                        error = errno;
                        written = offset;
                        return false;
                    }

                    if (result == 0)
                    {
                        error = LinuxErrno.InvalidArgument;
                        written = offset;
                        return false;
                    }

                    offset += (int)result;
                }
            }

            written = offset;
            return true;
        }
        finally
        {
            write.DangerousRelease();
        }
    }

    public void CloseRead()
    {
        var read = _read;
        _read = null;
        read?.Dispose();
    }

    public void CloseWrite()
    {
        var write = _write;
        _write = null;
        write?.Dispose();
    }

    public void Dispose()
    {
        CloseRead();
        CloseWrite();
    }

    private static int Descriptor(LinuxFileDescriptor? descriptor)
    {
        return descriptor is null
            ? throw new ObjectDisposedException(nameof(UnixPipe))
            : (int)descriptor.DangerousGetHandle();
    }
}
