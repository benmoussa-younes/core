// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Numerics;

namespace Core.Concurrency;

public sealed class Buffer<T>
{
    private T[] _array;

    internal Buffer(int capacity)
    {
        _array = new T[capacity];
    }

    public int Capacity => _array.Length;

    public Span<T> Span => _array.AsSpan();

    public Memory<T> Memory => _array;

    public Span<T> Ensure(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        if (_array.Length < length)
        {
            var rounded = (long)BitOperations.RoundUpToPowerOf2((uint)length);
            var size = rounded > int.MaxValue ? length : (int)rounded;
            _array = new T[Math.Max(size, 1)];
        }

        return _array.AsSpan();
    }
}
