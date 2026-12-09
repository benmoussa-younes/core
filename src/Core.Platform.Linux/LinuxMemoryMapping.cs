// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using Core.Primitives;
using Core.Results;

namespace Core.Platform.Linux;

public sealed unsafe class LinuxMemoryMapping : IMemoryMapping
{
    private void* _address;
    private bool _disposed;

    private LinuxMemoryMapping(void* address, long length)
    {
        _address = address;
        Length = length;
    }

    public long Length { get; }

    public static Result<LinuxMemoryMapping> Open(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!LinuxFileSystem.TryOpenReadNoBlockNoFollow(path, out var handle) || handle is null)
        {
            return Result<LinuxMemoryMapping>.Failure(Unreadable(
                path,
                new IOException($"open failed with errno {(int)LinuxFileSystem.LastError}.")));
        }

        try
        {
            return MapDescriptor((int)handle.DangerousGetHandle(), path);
        }
        finally
        {
            handle.Dispose();
        }
    }

    internal static Result<LinuxMemoryMapping> MapDescriptor(int descriptor, string path)
    {
        if (!LinuxFileSystem.TryStatDescriptor(descriptor, out var status))
        {
            return Result<LinuxMemoryMapping>.Failure(Unreadable(
                path,
                new IOException($"stat failed with errno {(int)LinuxFileSystem.LastError}.")));
        }

        if (status.Type != LinuxFileType.RegularFile || status.Size < 0)
        {
            return Result<LinuxMemoryMapping>.Failure(Unreadable(
                path,
                new IOException("the object is not a regular file.")));
        }

        return TryMap(descriptor, status.Size, path);
    }

    internal static Result<LinuxMemoryMapping> TryMap(int descriptor, long length, string path)
    {
        if (length == 0)
        {
            return Result<LinuxMemoryMapping>.Success(new LinuxMemoryMapping(null, 0));
        }

        var address = Interop.MMap(
            null,
            (nuint)length,
            Interop.ProtectionRead,
            Interop.MapPrivate,
            descriptor,
            0);

        if (address == Interop.MapFailed)
        {
            return Result<LinuxMemoryMapping>.Failure(Unreadable(
                path,
                new IOException($"mmap failed with errno {Marshal.GetLastPInvokeError()}.")));
        }

        return Result<LinuxMemoryMapping>.Success(new LinuxMemoryMapping(address, length));
    }

    public ReadOnlySpan<byte> Slice(long offset, int length)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (offset < 0 || length < 0 || offset > Length - length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                $"The slice (offset {offset}, length {length}) is outside the {Length}-byte mapping.");
        }

        return length == 0 ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>((byte*)_address + offset, length);
    }

    public bool Advise(LinuxMemoryAdvice advice)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return Length == 0 || TryAdviseAddress(_address, (nuint)Length, (int)advice);
    }

    internal static bool TryAdviseAddress(void* address, nuint length, int advice)
    {
        return OperatingSystem.IsLinux() && Interop.MAdvise(address, length, advice) == 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_address is not null)
        {
            _ = Interop.MUnmap(_address, (nuint)Length);
            _address = null;
        }

        GC.SuppressFinalize(this);
    }

    private static CoreError Unreadable(string path, Exception exception)
    {
        return new CoreError("io.unreadable", $"The file could not be mapped: '{PathRedaction.ForMessage(path)}': {exception.Message}");
    }
}
