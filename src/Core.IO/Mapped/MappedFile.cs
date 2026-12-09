// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;
using Core.Results;

namespace Core.IO.Mapped;

public sealed class MappedFile : IDisposable
{
    private readonly IMemoryMapping _mapping;
    private readonly ReaderWriterLockSlim _lifetime = new(LockRecursionPolicy.SupportsRecursion);
    private bool _disposed;

    private MappedFile(IMemoryMapping mapping)
    {
        _mapping = mapping;
    }

    public long Length => _mapping.Length;

    public static Result<MappedFile> Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Open(path, PortableMemoryMappingFactory.Instance);
    }

    public static Result<MappedFile> Open(string path, IMemoryMappingFactory factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(factory);

        var opened = factory.Open(path);

        if (opened.TryGetError(out var error))
        {
            return Result<MappedFile>.Failure(error);
        }

        return Result<MappedFile>.Success(new MappedFile(opened.Value));
    }

    public ReadOnlySpan<byte> Slice(long offset, int length)
    {
        _lifetime.EnterReadLock();

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _mapping.Slice(offset, length);
        }
        finally
        {
            _lifetime.ExitReadLock();
        }
    }

    internal IDisposable Lease()
    {
        _lifetime.EnterReadLock();

        if (_disposed)
        {
            _lifetime.ExitReadLock();
            throw new ObjectDisposedException(nameof(MappedFile));
        }

        return new LifetimeLease(this);
    }

    public void Dispose()
    {
        _lifetime.EnterWriteLock();

        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _mapping.Dispose();
        }
        finally
        {
            _lifetime.ExitWriteLock();
        }

        GC.SuppressFinalize(this);
    }

    private sealed class LifetimeLease(MappedFile owner) : IDisposable
    {
        private MappedFile? _owner = owner;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);

            owner?._lifetime.ExitReadLock();
        }
    }
}
