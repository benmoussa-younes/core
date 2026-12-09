// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.CompilerServices;

namespace Core.Concurrency;

internal sealed class ClaimCursor
{
    private readonly long _start;
    private readonly long _count;
    private readonly long _step;
    private readonly bool _simple;

    private long _claimed;

    internal ClaimCursor(long start, long count, long step)
    {
        _start = start;
        _count = count;
        _step = step;
        _simple = step == 1 && start >= 0 && count <= long.MaxValue - start;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryClaim(out long index)
    {
        var claimed = Interlocked.Increment(ref _claimed) - 1;

        if (claimed >= _count)
        {
            index = 0;
            return false;
        }

        index = _simple
            ? _start + claimed
            : (long)((Int128)_start + ((Int128)claimed * _step));
        return true;
    }
}
