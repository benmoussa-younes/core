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

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void A_unit_step_range_with_a_negative_start_runs_every_index(WorkPartition partition)
    {
        Assert.Equal([-1L, 0L], RunFor(partition, -1, 1, 1));
    }

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void A_unit_step_range_from_long_MinValue_runs_every_index(WorkPartition partition)
    {
        Assert.Equal(
            [long.MinValue, long.MinValue + 1, long.MinValue + 2],
            RunFor(partition, long.MinValue, long.MinValue + 3, 1));
    }

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void A_unit_step_range_with_two_indices_at_the_top_runs_once_each(WorkPartition partition)
    {
        Assert.Equal(
            [long.MaxValue - 2, long.MaxValue - 1],
            RunFor(partition, long.MaxValue - 2, long.MaxValue, 1));
    }

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void A_unit_step_range_with_one_index_at_the_top_runs_once(WorkPartition partition)
    {
        Assert.Equal([long.MaxValue - 1], RunFor(partition, long.MaxValue - 1, long.MaxValue, 1));
    }

    [Theory]
    [InlineData(WorkPartition.StaticChunks)]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    public void An_empty_unit_step_range_at_the_top_runs_nothing(WorkPartition partition)
    {
        Assert.Empty(RunFor(partition, long.MaxValue, long.MaxValue, 1));
    }

    [Fact]
    public void The_widest_unit_step_chunk_range_maps_its_last_ordinal()
    {
        var cursor = new ChunkCursor(0, long.MaxValue, step: 1);

        Assert.Equal(long.MaxValue - 1, cursor.IndexAt(long.MaxValue - 1));
    }

    [Fact]
    public void A_single_index_at_the_top_uses_the_general_path()
    {
        var claim = new ClaimCursor(long.MaxValue, 1, step: 1);
        var chunk = new ChunkCursor(long.MaxValue, 1, step: 1);

        Assert.True(claim.TryClaim(out var index));
        Assert.Equal(long.MaxValue, index);
        Assert.False(claim.TryClaim(out _));
        Assert.Equal(long.MaxValue, chunk.IndexAt(0));
    }

    [Fact]
    public void A_chunk_claim_clamps_the_last_length_to_the_range()
    {
        var cursor = new ChunkCursor(0, count: 5, step: 1);

        Assert.True(cursor.TryClaim(4, out var first, out var length));
        Assert.Equal(0, first);
        Assert.Equal(4, length);

        Assert.True(cursor.TryClaim(4, out first, out length));
        Assert.Equal(4, first);
        Assert.Equal(1, length);

        Assert.False(cursor.TryClaim(4, out _, out _));
    }

    [Fact]
    public void A_negative_strided_claim_stays_exact()
    {
        var claim = new ClaimCursor(-10, count: 4, step: 3);
        var chunk = new ChunkCursor(-10, count: 4, step: 3);

        long[] expected = [-10, -7, -4, -1];

        for (var ordinal = 0; ordinal < expected.Length; ordinal++)
        {
            Assert.True(claim.TryClaim(out var index));
            Assert.Equal(expected[ordinal], index);
            Assert.Equal(expected[ordinal], chunk.IndexAt(ordinal));
        }

        Assert.False(claim.TryClaim(out _));
    }

    [Fact]
    public void A_chunk_cursor_matches_the_general_formula_across_mixed_ranges()
    {
        var random = new Random(20261207);

        for (var sample = 0; sample < 100; sample++)
        {
            var start = random.NextInt64(-1000, 1000);
            var count = random.NextInt64(1, 100);
            var step = random.NextInt64(1, 20);
            var cursor = new ChunkCursor(start, count, step);

            for (var ordinal = 0; ordinal < count; ordinal++)
            {
                Assert.Equal(GeneralIndex(start, ordinal, step), cursor.IndexAt(ordinal));
            }
        }
    }

    [Fact]
    public void A_claim_cursor_matches_the_general_formula_across_mixed_ranges()
    {
        var random = new Random(20261207);

        for (var sample = 0; sample < 100; sample++)
        {
            var start = random.NextInt64(-1000, 1000);
            var count = random.NextInt64(1, 100);
            var step = random.NextInt64(1, 20);
            var cursor = new ClaimCursor(start, count, step);

            for (var ordinal = 0; ordinal < count; ordinal++)
            {
                Assert.True(cursor.TryClaim(out var index));
                Assert.Equal(GeneralIndex(start, ordinal, step), index);
            }

            Assert.False(cursor.TryClaim(out _));
        }
    }

    [Fact]
    public void A_unit_step_chunk_claim_at_the_long_boundary_runs_every_ordinal()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var seen = new System.Collections.Concurrent.ConcurrentBag<long>();

        var result = context.For(
            long.MaxValue - 6,
            long.MaxValue,
            1,
            seen.Add,
            new ConcurrencyOptions { Partition = WorkPartition.ClaimChunk, ClaimChunkSize = 1 });

        Assert.True(result.IsCompleted);
        Assert.Equal(
            [long.MaxValue - 6, long.MaxValue - 5, long.MaxValue - 4, long.MaxValue - 3, long.MaxValue - 2, long.MaxValue - 1],
            seen.Order().ToArray());
    }

    private static long[] RunFor(WorkPartition partition, long start, long end, long step)
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var seen = new System.Collections.Concurrent.ConcurrentBag<long>();

        var result = context.For(
            start,
            end,
            step,
            seen.Add,
            new ConcurrencyOptions { Partition = partition, ClaimChunkSize = 2 });

        Assert.True(result.IsCompleted);
        return seen.Order().ToArray();
    }

    private static long GeneralIndex(long start, long ordinal, long step) =>
        (long)((Int128)start + ((Int128)ordinal * step));
}
