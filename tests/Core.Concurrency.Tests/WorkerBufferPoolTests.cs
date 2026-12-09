// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Collections.Concurrent;

namespace Core.Concurrency.Tests;

[Collection(TimingSensitiveCollection.Name)]
public sealed class WorkerBufferPoolTests
{
    [Fact]
    public void Registering_a_negative_initial_capacity_is_a_programmer_error()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2 });

        Assert.Throws<ArgumentOutOfRangeException>(() => context.RegisterBufferPool<byte>(-1));
    }

    [Fact]
    public void A_pool_reports_its_initial_capacity_and_worker_count()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });
        using var pool = context.RegisterBufferPool<byte>(128);

        Assert.Equal(128, pool.InitialCapacity);
        Assert.Equal(4, pool.WorkerCount);
    }

    [Fact]
    public void A_pool_dispose_is_safe()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2 });
        var pool = context.RegisterBufferPool<byte>(16);

        pool.Dispose();
        pool.Dispose();
    }

    [Fact]
    public void A_buffer_starts_at_the_pool_capacity_and_grows_on_demand()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<int>(8);

        Buffer<int>? buffer = null;

        context.For(
            0,
            1,
            1,
            _ => buffer = context.WorkerBuffer(pool),
            new ConcurrencyOptions { Partition = WorkPartition.ClaimOne, WorkerCount = 1 });

        Assert.NotNull(buffer);
        Assert.Equal(8, buffer!.Capacity);

        var grown = buffer.Ensure(20);
        Assert.True(grown.Length >= 20);
        Assert.Equal(32, buffer.Capacity);

        var same = buffer.Ensure(10);
        Assert.Equal(32, same.Length);
        Assert.Equal(32, buffer.Capacity);
    }

    [Fact]
    public void A_buffer_memory_and_span_expose_the_same_storage()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<int>(4);

        Buffer<int>? buffer = null;
        context.Run(() => buffer = context.WorkerBuffer(pool));

        Assert.NotNull(buffer);

        var span = buffer!.Span;
        span[0] = 42;
        span[3] = 7;

        Assert.Equal(42, buffer.Memory.Span[0]);
        Assert.Equal(7, buffer.Memory.Span[3]);
    }

    [Fact]
    public void A_buffer_ensure_rejects_a_negative_length()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<byte>(4);

        Buffer<byte>? buffer = null;
        context.Run(() => buffer = context.WorkerBuffer(pool));

        Assert.NotNull(buffer);
        Assert.Throws<ArgumentOutOfRangeException>(() => buffer!.Ensure(-1));
    }

    [Fact]
    public void An_ensure_of_exactly_the_capacity_does_not_grow()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<byte>(4);

        Buffer<byte>? buffer = null;
        context.Run(() => buffer = context.WorkerBuffer(pool));

        var same = buffer!.Ensure(4);
        Assert.Equal(4, same.Length);
    }

    [Fact]
    public void A_null_pool_is_a_programmer_error()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });

        Assert.Throws<ArgumentNullException>(() => context.WorkerBuffer<byte>(null!));
    }

    [Fact]
    public void Reading_a_buffer_outside_a_worker_is_a_programmer_error()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<byte>(4);

        Assert.Throws<InvalidOperationException>(() => context.WorkerBuffer(pool));
    }

    [Fact]
    public void Each_worker_gets_its_own_buffer_never_shared()
    {
        const int workers = 4;
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = workers });
        using var pool = context.RegisterBufferPool<int>(16);

        var perWorker = new ConcurrentDictionary<long, Buffer<int>>();
        var identities = new ConcurrentDictionary<Buffer<int>, byte>();

        for (var round = 0; round < 5; round++)
        {
            using var arrived = new CountdownEvent(workers);

            context.For(
                0,
                workers,
                1,
                _ =>
                {
                    var buffer = context.WorkerBuffer(pool);
                    identities.TryAdd(buffer, 0);

                    if (perWorker.TryGetValue(context.WorkerIndex, out var first))
                    {
                        Assert.Same(first, buffer);
                    }
                    else
                    {
                        perWorker[context.WorkerIndex] = buffer;
                    }

                    arrived.Signal();
                    Assert.True(arrived.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
                },
                new ConcurrencyOptions { WorkerCount = workers, Partition = WorkPartition.ClaimOne });
        }

        Assert.Equal(workers, perWorker.Count);
        Assert.Equal(perWorker.Count, identities.Count);
    }

    [Fact]
    public void A_grown_worker_gets_its_own_buffer()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            MaximumPoolSize = 4,
            WorkerStackBytes = 1024 * 1024,
        });
        using var pool = context.RegisterBufferPool<int>(8);

        var perWorker = new ConcurrentDictionary<long, Buffer<int>>();
        var identities = new ConcurrentDictionary<Buffer<int>, byte>();

        for (var round = 0; round < 20; round++)
        {
            context.For(
                0,
                4,
                1,
                _ => context.For(
                    0,
                    64,
                    1,
                    _ =>
                    {
                        var buffer = context.WorkerBuffer(pool);
                        identities.TryAdd(buffer, 0);

                        if (perWorker.TryGetValue(context.WorkerIndex, out var first))
                        {
                            Assert.Same(first, buffer);
                        }
                        else
                        {
                            perWorker[context.WorkerIndex] = buffer;
                        }
                    },
                    new ConcurrencyOptions { WorkerCount = 4 }),
                new ConcurrencyOptions { WorkerCount = 4 });
        }

        Assert.NotEmpty(perWorker);
        Assert.Equal(perWorker.Count, identities.Count);
    }

    [Fact]
    public void A_scratch_buffer_body_is_pooled_and_allocates_nothing_per_item()
    {
        var measurement = Measure.BufferedBody(workers: 8, items: 50_000, payload: 256);

        Assert.True(
            measurement.PooledNsPerItem < measurement.ArrayPoolNsPerItem * 4,
            $"pooled {measurement.PooledNsPerItem:F1} ns/item vs ArrayPool {measurement.ArrayPoolNsPerItem:F1} ns/item");

        Assert.True(measurement.AllocatedBytesForTwoThousandItems < 50_000, $"allocated {measurement.AllocatedBytesForTwoThousandItems} B");
    }
}
