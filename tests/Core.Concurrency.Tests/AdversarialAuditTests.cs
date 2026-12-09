// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Collections.Concurrent;
using Core.Concurrency.Platform.Linux;

namespace Core.Concurrency.Tests;

public sealed class AdversarialAuditTests
{
    private static int PhysicalCeiling => ProcessorTopology.PhysicalCoreCount();

    private static int LogicalCeiling => ProcessorTopology.LogicalProcessorCount();


    [Fact]
    public void Many_independent_contexts_do_not_multiply_the_budget_inside_one_context()
    {
        using var first = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });
        using var second = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        RunWithTimeout(
            () => Parallel.Invoke(
                () => first.For(0, 8, 1, _ => first.For(0, 8, 1, _ => { }), new ConcurrencyOptions { WorkerCount = 8 }),
                () => second.For(0, 8, 1, _ => second.For(0, 8, 1, _ => { }), new ConcurrencyOptions { WorkerCount = 8 })),
            TimeSpan.FromSeconds(30));

        Assert.True(first.WorkerCount <= PhysicalCeiling, $"first holds {first.WorkerCount}");
        Assert.True(second.WorkerCount <= PhysicalCeiling, $"second holds {second.WorkerCount}");
    }

    [Fact]
    public void A_bounded_recursion_shares_the_budget_and_never_multiplies_it()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 8 * 1024 * 1024,
        });

        var maxObserved = 0;
        var leaves = 0;
        const int depth = 200;

        RunWithTimeout(
            () =>
            {
                void Recurse(int remaining)
                {
                    context.For(
                        0,
                        1,
                        1,
                        _ =>
                        {
                            var seen = context.WorkerCount;
                            var current = Volatile.Read(ref maxObserved);
                            if (seen > current)
                            {
                                Interlocked.CompareExchange(ref maxObserved, seen, current);
                            }

                            if (remaining == 0)
                            {
                                Interlocked.Increment(ref leaves);
                                return;
                            }

                            Recurse(remaining - 1);
                        },
                        new ConcurrencyOptions { WorkerCount = 2 });
                }

                Recurse(depth);
            },
            TimeSpan.FromSeconds(60));

        Assert.Equal(1, leaves);
        Assert.True(maxObserved <= PhysicalCeiling, $"pool reached {maxObserved}, ceiling {PhysicalCeiling}");
    }

    [Fact]
    public void A_wide_recursion_at_the_ceiling_completes_without_aborting_the_process()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 8 * 1024 * 1024,
        });

        var leaves = 0;

        RunWithTimeout(
            () =>
            {
                void Recurse(int depth)
                {
                    if (depth == 0)
                    {
                        Interlocked.Increment(ref leaves);
                        return;
                    }

                    context.For(0, 3, 1, _ => Recurse(depth - 1), new ConcurrencyOptions { WorkerCount = 3 });
                }

                Recurse(8);
            },
            TimeSpan.FromSeconds(60));

        Assert.Equal((int)Math.Pow(3, 8), leaves);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    [Fact]
    public void An_io_workload_never_passes_the_logical_ceiling_even_nested()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            Workload = WorkloadKind.IoBound,
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        RunWithTimeout(
            () => context.For(
                0,
                32,
                1,
                _ => context.For(0, 32, 1, _ => { }, new ConcurrencyOptions { WorkerCount = 32 }),
                new ConcurrencyOptions { WorkerCount = 32 }),
            TimeSpan.FromSeconds(30));

        Assert.True(context.WorkerCount <= LogicalCeiling, $"pool holds {context.WorkerCount}, ceiling {LogicalCeiling}");
    }


    [Fact]
    public void A_front_failure_with_a_slow_lower_index_still_reports_the_lowest_index()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var result = context.For(
            0,
            8,
            1,
            index =>
            {
                if (index == 0)
                {
                    Thread.Sleep(150);
                    throw new InvalidOperationException("i0");
                }

                if (index == 1)
                {
                    throw new InvalidOperationException("i1");
                }

                Thread.Sleep(500);
            },
            new ConcurrencyOptions
            {
                Partition = WorkPartition.ClaimOne,
                AbortMode = AbortMode.Front,
                AbortAction = _ => { },
            });

        Assert.Equal(ConcurrencyStatus.Aborted, result.Status);
        Assert.Equal("i0", result.FirstFailure!.Message);
    }

    [Fact]
    public void A_front_failure_at_the_front_ordinal_returns_without_waiting_for_the_wave()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 8 });

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var result = context.For(
            0,
            64,
            1,
            index =>
            {
                if (index == 0)
                {
                    throw new InvalidOperationException("i0");
                }

                Thread.Sleep(200);
            },
            new ConcurrencyOptions
            {
                Partition = WorkPartition.ClaimOne,
                AbortMode = AbortMode.Front,
                AbortAction = _ => { },
            });

        stopwatch.Stop();

        Assert.Equal("i0", result.FirstFailure!.Message);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(150), $"front abort took {stopwatch.Elapsed.TotalMilliseconds:F1} ms");
    }

    [Fact]
    public void A_front_failure_unblocked_by_its_abort_action_still_surfaces_the_lowest_index()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });
        using var release = new ManualResetEventSlim(false);

        var result = context.For(
            0,
            4,
            1,
            index =>
            {
                if (index == 0)
                {
                    _ = release.Wait(TimeSpan.FromSeconds(30));
                    throw new InvalidOperationException("i0");
                }

                if (index == 1)
                {
                    throw new InvalidOperationException("i1");
                }
            },
            new ConcurrencyOptions
            {
                Partition = WorkPartition.ClaimOne,
                AbortMode = AbortMode.Front,
                AbortAction = _ => release.Set(),
            });

        Assert.Equal("i0", result.FirstFailure!.Message);
    }

    [Fact]
    public void Run_treats_front_and_drain_identically_for_a_single_task()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        foreach (var mode in new[] { AbortMode.Front, AbortMode.Drain })
        {
            var result = context.Run(
                () => throw new InvalidOperationException("boom"),
                new ConcurrencyOptions { AbortMode = mode, AbortAction = _ => { } });

            Assert.Equal(ConcurrencyStatus.Aborted, result.Status);
            Assert.Equal("boom", result.FirstFailure!.Message);
        }
    }

    [Fact]
    public async Task The_lowest_index_failure_holds_under_repeated_concurrent_load()
    {
        var token = TestContext.Current.CancellationToken;
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 8 });
        using var loadStop = new CancellationTokenSource();

        var load = Task.Run(
            () =>
            {
                var sink = 0L;
                while (!loadStop.IsCancellationRequested)
                {
                    sink += Environment.TickCount64;
                }

                GC.KeepAlive(sink);
            },
            token);

        try
        {
            foreach (var partition in new[] { WorkPartition.ClaimOne, WorkPartition.ClaimChunk })
            {
                for (var run = 0; run < 30; run++)
                {
                    var result = context.For(
                        0,
                        64,
                        1,
                        index =>
                        {
                            if (index is 10 or 40 or 55)
                            {
                                throw new InvalidOperationException($"i{index}");
                            }

                            Thread.SpinWait(200);
                        },
                        new ConcurrencyOptions { Partition = partition, ClaimChunkSize = 8 });

                    Assert.Equal(ConcurrencyStatus.Aborted, result.Status);
                    Assert.Equal("i10", result.FirstFailure!.Message);
                }
            }
        }
        finally
        {
            loadStop.Cancel();
            await load.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }


    [Theory]
    [InlineData(WorkPartition.ClaimOne)]
    [InlineData(WorkPartition.ClaimChunk)]
    [InlineData(WorkPartition.StaticChunks)]
    public void A_range_spanning_the_whole_long_domain_runs_every_ordinal_once(WorkPartition partition)
    {
        long[] expected = [long.MinValue, -1, long.MaxValue - 1];
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var seen = new ConcurrentBag<long>();

        var result = context.For(
            long.MinValue,
            long.MaxValue,
            long.MaxValue,
            seen.Add,
            new ConcurrencyOptions { Partition = partition, ClaimChunkSize = 64 });

        Assert.True(result.IsCompleted);
        Assert.Equal(expected, seen.Order().ToArray());
    }

    [Fact]
    public void A_chunk_cursor_past_the_end_claims_nothing_and_never_wraps()
    {
        var cursor = new ChunkCursor(start: 0, count: 5, step: 1);

        var claimed = new List<(long First, int Length)>();
        while (cursor.TryClaim(chunkSize: 2, out var first, out var length))
        {
            claimed.Add((first, length));
        }

        Assert.Equal([(0L, 2), (2L, 2), (4L, 1)], claimed);

        Assert.False(cursor.TryClaim(2, out _, out var empty));
        Assert.Equal(0, empty);
    }

    [Fact]
    public void Every_index_runs_once_when_the_chunk_size_exceeds_the_count_by_a_lot()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var visits = new ConcurrentDictionary<long, int>();
        var result = context.For(
            100,
            130,
            1,
            index => visits.AddOrUpdate(index, 1, static (_, current) => current + 1),
            new ConcurrencyOptions { Partition = WorkPartition.ClaimChunk, ClaimChunkSize = int.MaxValue });

        Assert.True(result.IsCompleted);
        Assert.Equal(30, visits.Count);
        Assert.All(visits.Values, value => Assert.Equal(1, value));
    }


    [Fact]
    public void Front_and_Drain_both_surface_the_same_first_failure_on_a_single_fault()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var drain = context.For(
            0,
            64,
            1,
            index =>
            {
                if (index == 20)
                {
                    throw new InvalidOperationException("i20");
                }

                Thread.Sleep(2);
            },
            new ConcurrencyOptions { Partition = WorkPartition.ClaimOne, AbortMode = AbortMode.Drain });

        var front = context.For(
            0,
            64,
            1,
            index =>
            {
                if (index == 20)
                {
                    throw new InvalidOperationException("i20");
                }

                Thread.Sleep(2);
            },
            new ConcurrencyOptions { Partition = WorkPartition.ClaimOne, AbortMode = AbortMode.Front, AbortAction = _ => { } });

        Assert.Equal(drain.FirstFailure!.Message, front.FirstFailure!.Message);
    }

    [Fact]
    public void A_run_that_ignores_front_still_runs_no_body_after_it_returns()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var running = 0;
        var result = context.Run(
            () =>
            {
                Interlocked.Increment(ref running);
                Thread.Sleep(20);
                Interlocked.Decrement(ref running);
                throw new InvalidOperationException("run");
            },
            new ConcurrencyOptions { AbortMode = AbortMode.Front, AbortAction = _ => { } });

        Assert.Equal(ConcurrencyStatus.Aborted, result.Status);
        Assert.Equal(0, Volatile.Read(ref running));
    }


    [Fact]
    public void Every_worker_gets_its_own_buffer_and_no_buffer_is_shared()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });
        var pool = context.RegisterBufferPool<byte>(initialCapacity: 16);

        var buffersByWorker = new ConcurrentDictionary<long, object>();
        var shared = 0;

        for (var round = 0; round < 20; round++)
        {
            context.For(
                0,
                2,
                1,
                _ => context.For(
                    0,
                    64,
                    1,
                    _ =>
                    {
                        var buffer = context.WorkerBuffer(pool);
                        var me = context.WorkerIndex;

                        buffersByWorker.AddOrUpdate(
                            me,
                            buffer,
                            (_, existing) =>
                            {
                                if (!ReferenceEquals(existing, buffer))
                                {
                                    Interlocked.Increment(ref shared);
                                }

                                return existing;
                            });
                    },
                    new ConcurrencyOptions { WorkerCount = 64 }),
                new ConcurrencyOptions { WorkerCount = 2 });
        }

        Assert.Equal(0, shared);

        Assert.NotEmpty(buffersByWorker);
        Assert.True(
            buffersByWorker.Count <= context.WorkerCount,
            $"{buffersByWorker.Count} buffers for {context.WorkerCount} workers");
    }

    [Fact]
    public void A_buffer_grown_by_one_worker_keeps_its_capacity_for_the_next_call()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        var pool = context.RegisterBufferPool<int>(initialCapacity: 4);

        var grown = 0;
        context.Run(() =>
        {
            var buffer = context.WorkerBuffer(pool);
            Assert.True(buffer.Ensure(100).Length >= 100);
            grown = buffer.Capacity;
        });

        context.Run(() =>
        {
            var buffer = context.WorkerBuffer(pool);
            Assert.Equal(grown, buffer.Capacity);
        });
    }

    [Fact]
    public void A_buffer_ensure_above_the_power_of_two_cap_is_not_a_negative_length()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 1 });
        using var pool = context.RegisterBufferPool<byte>(initialCapacity: 4);

        Buffer<byte>? buffer = null;
        context.Run(() => buffer = context.WorkerBuffer(pool));

        Assert.NotNull(buffer);

        var threw = Record.Exception(() => buffer!.Ensure(1_500_000_000));
        Assert.True(
            threw is null or OutOfMemoryException,
            $"expected null or OutOfMemoryException, got {threw?.GetType().Name}: {threw?.Message}");
    }


    [Fact]
    public async Task A_bounded_queue_survives_a_many_producer_many_consumer_hammer()
    {
        const int producers = 6;
        const int consumers = 6;
        const int perProducer = 4_000;
        const int total = producers * perProducer;

        using var queue = new BoundedQueue<int>(32);
        var seen = new ConcurrentDictionary<int, int>();
        var consumed = 0;
        var token = TestContext.Current.CancellationToken;

        var consumerTasks = new Task[consumers];
        for (var index = 0; index < consumers; index++)
        {
            consumerTasks[index] = Task.Run(() =>
            {
                while (queue.Pop(out var item))
                {
                    seen.AddOrUpdate(item, 1, static (_, current) => current + 1);
                    Interlocked.Increment(ref consumed);
                }
            }, token);
        }

        var producerTasks = new Task[producers];
        for (var producer = 0; producer < producers; producer++)
        {
            var start = producer * perProducer;
            producerTasks[producer] = Task.Run(() =>
            {
                for (var offset = 0; offset < perProducer; offset++)
                {
                    if (!queue.Push(start + offset))
                    {
                        return;
                    }
                }
            }, token);
        }

        await Task.WhenAll(producerTasks).WaitAsync(TimeSpan.FromSeconds(60), token);
        queue.Close();
        await Task.WhenAll(consumerTasks).WaitAsync(TimeSpan.FromSeconds(60), token);

        Assert.Equal(total, consumed);
        Assert.Equal(total, seen.Count);
        Assert.All(seen.Values, count => Assert.Equal(1, count));
    }


    [Fact]
    public void Disposing_after_a_front_abort_waits_for_the_background_drain()
    {
        var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 8 });
        var running = 0;

        for (var round = 0; round < 5; round++)
        {
            _ = context.For(
                0,
                64,
                1,
                index =>
                {
                    if (index == 0)
                    {
                        throw new InvalidOperationException("front");
                    }

                    Interlocked.Increment(ref running);
                    Thread.Sleep(30);
                    Interlocked.Decrement(ref running);
                },
                new ConcurrencyOptions
                {
                    Partition = WorkPartition.ClaimOne,
                    AbortMode = AbortMode.Front,
                    AbortAction = _ => { },
                });
        }

        context.Dispose();

        Assert.Equal(0, Volatile.Read(ref running));
    }

    [Fact]
    public void A_pool_never_shrinks_after_a_grow_even_across_many_aborts()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        var grew = 0;
        RunWithTimeout(
            () => context.For(
                0,
                8,
                1,
                _ => context.For(0, 8, 1, _ => { }, new ConcurrencyOptions { WorkerCount = 8 }),
                new ConcurrencyOptions { WorkerCount = 8 }),
            TimeSpan.FromSeconds(30));

        grew = context.WorkerCount;

        for (var round = 0; round < 20; round++)
        {
            _ = context.For(0, 16, 1, _ => throw new InvalidOperationException("x"), new ConcurrencyOptions { Partition = WorkPartition.ClaimOne });
        }

        Assert.Equal(grew, context.WorkerCount);
    }

    private static void RunWithTimeout(Action body, TimeSpan timeout)
    {
        var token = TestContext.Current.CancellationToken;
        var task = Task.Run(body, token);

        try
        {
            task.Wait(timeout, token);
        }
        catch (AggregateException exception)
        {
            throw exception.InnerExceptions.Count == 1 ? exception.InnerExceptions[0] : exception;
        }
    }
}
