// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency.Tests;

/// <summary>
/// Guards the unit-step fast path of the two claim cursors: the shortcut must
/// return exactly the indices the Int128 formula returns, including at the
/// long range's edges, and it must not be taken where the range can leave it.
/// </summary>
public sealed class ClaimCursorFastPathTests
{
    [Fact]
    public void A_unit_step_cursor_claims_the_same_indices_as_the_general_formula()
    {
        const long start = 7;
        const long count = 5;
        var cursor = new ClaimCursor(start, count, step: 1);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(GeneralIndex(start, ordinal, step: 1), index);
        }

        Assert.False(cursor.TryClaim(out _));
    }

    [Fact]
    public void A_strided_cursor_claims_the_same_indices_as_the_general_formula()
    {
        const long start = 7;
        const long count = 5;
        const long step = 3;
        var cursor = new ClaimCursor(start, count, step);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(GeneralIndex(start, ordinal, step), index);
        }

        Assert.False(cursor.TryClaim(out _));
    }

    [Fact]
    public void A_chunk_cursor_maps_every_ordinal_with_the_general_formula()
    {
        const long start = 5;
        const long count = 100;
        const long step = 3;
        var cursor = new ChunkCursor(start, count, step);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.Equal(GeneralIndex(start, ordinal, step), cursor.IndexAt(ordinal));
        }
    }

    [Fact]
    public void A_unit_step_range_at_the_long_boundary_maps_without_overflowing()
    {
        const long start = long.MaxValue - 6;
        const long count = 6;
        var cursor = new ClaimCursor(start, count, step: 1);
        var chunk = new ChunkCursor(start, count, step: 1);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(start + ordinal, index);
            Assert.Equal(start + ordinal, chunk.IndexAt(ordinal));
        }

        Assert.False(cursor.TryClaim(out _));
    }

    [Fact]
    public void A_range_whose_last_index_is_long_MaxValue_uses_the_general_path()
    {
        // WHY: this range's last index is long.MaxValue, so `start + count` overflows; the fast path stays off and the Int128 path maps every index exactly.
        const long start = long.MaxValue - 2;
        const long count = 3;
        var cursor = new ClaimCursor(start, count, step: 1);
        var chunk = new ChunkCursor(start, count, step: 1);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(GeneralIndex(start, ordinal, step: 1), index);
            Assert.Equal(GeneralIndex(start, ordinal, step: 1), chunk.IndexAt(ordinal));
        }

        Assert.Equal(long.MaxValue, chunk.IndexAt(count - 1));
        Assert.False(cursor.TryClaim(out _));
    }

    [Fact]
    public void A_negative_start_uses_the_general_path_and_stays_exact()
    {
        const long start = -10;
        const long count = 4;
        var cursor = new ClaimCursor(start, count, step: 1);
        var chunk = new ChunkCursor(start, count, step: 1);

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(start + ordinal, index);
            Assert.Equal(start + ordinal, chunk.IndexAt(ordinal));
        }

        Assert.False(cursor.TryClaim(out _));
    }

    [Fact]
    public void A_huge_stride_from_long_MinValue_uses_the_general_path()
    {
        const long start = long.MinValue;
        const long count = 3;
        const long step = long.MaxValue;
        var cursor = new ClaimCursor(start, count, step);
        var chunk = new ChunkCursor(start, count, step);

        long[] expected = [long.MinValue, -1, long.MaxValue - 1];

        for (var ordinal = 0; ordinal < count; ordinal++)
        {
            Assert.True(cursor.TryClaim(out var index));
            Assert.Equal(expected[ordinal], index);
            Assert.Equal(expected[ordinal], chunk.IndexAt(ordinal));
        }

        Assert.False(cursor.TryClaim(out _));
    }

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void A_unit_step_range_ending_at_the_long_boundary_runs_every_index(WorkPartition partition)
    {
        // WHY: this is the real path for the Wave.Slice unit-step arm; the last index is long.MaxValue - 1, the largest an exclusive end can reach.
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var seen = new System.Collections.Concurrent.ConcurrentBag<long>();

        var result = context.For(
            long.MaxValue - 6,
            long.MaxValue,
            1,
            seen.Add,
            new ConcurrencyOptions { Partition = partition, ClaimChunkSize = 2 });

        Assert.True(result.IsCompleted);
        Assert.Equal(
            [long.MaxValue - 6, long.MaxValue - 5, long.MaxValue - 4, long.MaxValue - 3, long.MaxValue - 2, long.MaxValue - 1],
            seen.Order().ToArray());
    }

    private static long GeneralIndex(long start, long ordinal, long step) =>
        (long)((Int128)start + ((Int128)ordinal * step));
}
