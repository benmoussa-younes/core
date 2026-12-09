// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using Core.Results;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class UnixLockedMemory : IDisposable
{
    private readonly byte[] _buffer;
    private GCHandle _handle;
    private int _disposed;

    private UnixLockedMemory(byte[] buffer, GCHandle handle)
    {
        _buffer = buffer;
        _handle = handle;
    }

    public Span<byte> Span
    {
        get
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            return _buffer;
        }
    }

    public int Length => _buffer.Length;

    public static unsafe Result<UnixLockedMemory> Lock(byte[] buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        if (buffer.Length == 0)
        {
            throw new ArgumentException("A locked buffer must not be empty.", nameof(buffer));
        }

        if (!OperatingSystem.IsLinux())
        {
            return Result<UnixLockedMemory>.Failure(
                new CoreError(CoreErrorCodes.UnixMemoryLockFailed, "mlock is only available on Linux."));
        }

        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);

        if (Interop.MLock(handle.AddrOfPinnedObject().ToPointer(), (nuint)buffer.Length) != 0)
        {
            var errno = (LinuxErrno)Marshal.GetLastPInvokeError();
            handle.Free();
            return Result<UnixLockedMemory>.Failure(
                new CoreError(CoreErrorCodes.UnixMemoryLockFailed, $"mlock failed: {errno}."));
        }

        return Result<UnixLockedMemory>.Success(new UnixLockedMemory(buffer, handle));
    }

    public unsafe void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CryptographicOperations.ZeroMemory(_buffer);
        _ = Interop.MUnlock(_handle.AddrOfPinnedObject().ToPointer(), (nuint)_buffer.Length);
        _handle.Free();
        GC.SuppressFinalize(this);
    }

    ~UnixLockedMemory()
    {
        Dispose();
    }
}
