// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.CompilerServices;

namespace Core.Concurrency;

internal sealed class ChunkCursor
{
    private readonly long _start;
    private readonly long _count;
    private readonly long _step;
    private readonly bool _simple;

    private long _claimed;

    internal ChunkCursor(long start, long count, long step)
    {
        _start = start;
        _count = count;
        _step = step;
        _simple = step == 1 && start >= 0 && count <= long.MaxValue - start;
    }

    internal long Step => _step;

    internal bool TryClaim(int chunkSize, out long firstOrdinal, out int length)
    {
        var claimed = Interlocked.Add(ref _claimed, chunkSize) - chunkSize;

        if (claimed >= _count)
        {
            firstOrdinal = 0;
            length = 0;
            return false;
        }

        var remaining = _count - claimed;
        length = remaining < chunkSize ? (int)remaining : chunkSize;
        firstOrdinal = claimed;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal long IndexAt(long ordinal) => _simple
        ? _start + ordinal
        : (long)((Int128)_start + ((Int128)ordinal * _step));
}
