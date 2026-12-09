// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Diagnostics;

namespace Core.Concurrency.Tests;

internal static class Measure
{
    internal static double Best(Action body, int iterations, int warmup, Func<double, double> action)
    {
        for (var index = 0; index < warmup; index++)
        {
            body();
        }

        var best = double.MaxValue;

        for (var index = 0; index < iterations; index++)
        {
            var stopwatch = Stopwatch.StartNew();
            body();
            stopwatch.Stop();
            best = Math.Min(best, action(stopwatch.Elapsed.TotalMilliseconds));
        }

        return best;
    }

    internal static BufferMeasurement BufferedBody(int workers, int items, int payload)
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = workers });
        using var pool = context.RegisterBufferPool<byte>(payload);

        long sink = 0;

        double NsPerItem(Action body) => Best(
            body,
            iterations: 21,
            warmup: 10,
            action: elapsedMs => elapsedMs * 1e6 / items);

        void PooledBody() => context.For(
            0,
            items,
            1,
            index => sink ^= Sum(index, context.WorkerBuffer(pool).Ensure(payload)[..payload]),
            new ConcurrencyOptions { Partition = WorkPartition.ClaimChunk });

        void ArrayPoolBody() => context.For(
            0,
            items,
            1,
            index =>
            {
                var rented = ArrayPool<byte>.Shared.Rent(payload);
                try
                {
                    sink ^= Sum(index, rented.AsSpan(0, payload));
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(rented);
                }
            },
            new ConcurrencyOptions { Partition = WorkPartition.ClaimChunk });

        for (var warmup = 0; warmup < 10; warmup++)
        {
            PooledBody();
            ArrayPoolBody();
        }

        var arrayPool = NsPerItem(ArrayPoolBody);
        var pooled = NsPerItem(PooledBody);

        var before = GC.GetAllocatedBytesForCurrentThread();

        context.For(
            0,
            2_000,
            1,
            index => sink ^= Sum(index, context.WorkerBuffer(pool).Ensure(payload)[..payload]),
            new ConcurrencyOptions { Partition = WorkPartition.ClaimChunk });

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        return new BufferMeasurement(pooled, arrayPool, allocated);
    }

    private static long Sum(long seed, Span<byte> span)
    {
        for (var index = 0; index < span.Length; index++)
        {
            span[index] = (byte)(seed + index);
        }

        long sum = 0;
        foreach (var value in span)
        {
            sum += value;
        }

        return sum;
    }

    internal readonly record struct BufferMeasurement(
        double PooledNsPerItem,
        double ArrayPoolNsPerItem,
        long AllocatedBytesForTwoThousandItems);
}
