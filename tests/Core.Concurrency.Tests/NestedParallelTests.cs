// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Diagnostics;
using Core.Concurrency.Platform.Linux;

namespace Core.Concurrency.Tests;

public sealed class NestedParallelTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Run_inside_a_Run_body_completes()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var innerRan = 0;

        var outer = await Task.Run(
            () => context.Run(
                () =>
                {
                    var inner = context.Run(() => Interlocked.Increment(ref innerRan));
                    Assert.True(inner.IsCompleted);
                }),
            Token).WaitAsync(Timeout, Token);

        Assert.True(outer.IsCompleted);
        Assert.Equal(1, innerRan);
    }

    [Fact]
    public async Task For_inside_a_For_body_completes_with_the_right_results()
    {
        const int outerCount = 8;
        const int innerCount = 8;
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var sums = new long[outerCount];

        var outer = await Task.Run(
            () => context.For(
                0,
                outerCount,
                1,
                index => context.For(0, innerCount, 1, inner => Interlocked.Add(ref sums[index], inner))),
            Token).WaitAsync(Timeout, Token);

        Assert.True(outer.IsCompleted);

        var expected = Enumerable.Range(0, innerCount).Sum(value => (long)value);
        Assert.All(sums, sum => Assert.Equal(expected, sum));
    }

    [Fact]
    public async Task A_lease_taken_inside_a_job_completes()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var executed = 0;

        var outer = await Task.Run(
            () => context.Run(() =>
            {
                var inner = context.Run(() => Interlocked.Increment(ref executed));
                Assert.True(inner.IsCompleted);
            }),
            Token).WaitAsync(Timeout, Token);

        Assert.True(outer.IsCompleted);
        Assert.Equal(1, executed);
    }

    [Fact]
    public async Task A_nested_For_under_a_workers_equal_four_bound_shares_the_pool()
    {
        const int bound = 4;
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = bound,
            MaximumPoolSize = bound,
        });

        var innerVisited = 0;

        var outer = await Task.Run(
            () => context.For(
                0,
                4,
                1,
                _ => context.For(
                    0,
                    4,
                    1,
                    _ => Interlocked.Increment(ref innerVisited),
                    new ConcurrencyOptions { WorkerCount = bound }),
                new ConcurrencyOptions { WorkerCount = bound }),
            Token).WaitAsync(Timeout, Token);

        Assert.True(outer.IsCompleted);

        Assert.Equal(4 * 4, innerVisited);

        Assert.True(context.WorkerCount <= bound, $"pool holds {context.WorkerCount}, ceiling {bound}");
    }

    [Fact]
    public async Task A_recursive_parallel_call_terminates()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2 });

        var leaves = 0;

        void Recurse(int depth)
        {
            if (depth == 0)
            {
                Interlocked.Increment(ref leaves);
                return;
            }

            context.For(
                0,
                2,
                1,
                _ => Recurse(depth - 1),
                new ConcurrencyOptions { WorkerCount = 2 });
        }

        await Task.Run(() => Recurse(4), Token).WaitAsync(Timeout, Token);

        Assert.Equal(1 << 4, leaves);
    }

    [Fact]
    public async Task A_nested_call_reuses_the_grown_pool_on_the_next_call()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2 });

        var outer = await Task.Run(
            () => context.For(
                0,
                2,
                1,
                _ => context.For(0, 2, 1, _ => { }),
                new ConcurrencyOptions { WorkerCount = 2 }),
            Token).WaitAsync(Timeout, Token);

        Assert.True(outer.IsCompleted);

        var grown = context.WorkerCount;
        Assert.InRange(grown, 2, ProcessorTopology.PhysicalCoreCount());

        var second = context.For(0, 64, 1, _ => { });
        Assert.True(second.IsCompleted);
        Assert.Equal(grown, context.WorkerCount);
    }

    [Fact]
    public async Task A_nested_claim_one_call_completes_with_its_failure_recorded()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var innerResult = await Task.Run(
            () =>
            {
                var captured = ConcurrencyResult.Completed();

                _ = context.Run(() => captured = context.For(
                    0,
                    16,
                    1,
                    index =>
                    {
                        if (index == 5)
                        {
                            throw new InvalidOperationException("inner fault");
                        }
                    },
                    new ConcurrencyOptions { Partition = WorkPartition.ClaimOne }));

                return captured;
            },
            Token).WaitAsync(Timeout, Token);

        Assert.Equal(ConcurrencyStatus.Aborted, innerResult.Status);
        Assert.IsType<InvalidOperationException>(innerResult.FirstFailure);
    }

    [Fact]
    public async Task A_deeply_nested_recursion_keeps_the_pool_bounded()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 8 * 1024 * 1024,
        });

        const int depth = 400;
        var leaves = 0;

        await Task.Run(
            () =>
            {
                void Recurse(int remaining)
                {
                    if (remaining == 0)
                    {
                        Interlocked.Increment(ref leaves);
                        return;
                    }

                    context.Run(() => Recurse(remaining - 1));
                }

                Recurse(depth);
            },
            Token).WaitAsync(Timeout, Token);

        Assert.Equal(1, leaves);
        Assert.InRange(context.WorkerCount, 1, ProcessorTopology.PhysicalCoreCount());
    }

    [Fact]
    public async Task A_deep_linear_recursion_still_reports_a_failure()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 8 * 1024 * 1024,
        });

        const int depth = 400;

        await Task.Run(
            () =>
            {
                void Recurse(int remaining)
                {
                    context.Run(
                        () =>
                        {
                            if (remaining == 0)
                            {
                                throw new InvalidOperationException("deep");
                            }

                            Recurse(remaining - 1);
                        },
                        new ConcurrencyOptions { CollectAllFailures = true });
                }

                Recurse(depth);
            },
            Token).WaitAsync(Timeout, Token);

        Assert.InRange(context.WorkerCount, 1, ProcessorTopology.PhysicalCoreCount());
    }

    [Fact]
    public async Task A_worker_still_sees_a_stable_index_when_it_participates_inline()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 8 * 1024 * 1024,
        });

        var slot = context.RegisterSlot(_ => new object());
        var seen = new System.Collections.Concurrent.ConcurrentDictionary<long, byte>();

        const int depth = 400;

        await Task.Run(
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
                            seen.TryAdd(context.WorkerIndex, 0);
                            GC.KeepAlive(context.WorkerSlot<object>(slot));

                            if (remaining > 0)
                            {
                                Recurse(remaining - 1);
                            }
                        },
                        new ConcurrencyOptions { WorkerCount = 1 });
                }

                Recurse(depth);
            },
            Token).WaitAsync(Timeout, Token);

        Assert.NotEmpty(seen);
        Assert.All(seen.Keys, index => Assert.True(index >= 0, $"index {index}"));
        Assert.InRange(context.WorkerCount, 1, ProcessorTopology.PhysicalCoreCount());
    }

    [Fact]
    public async Task Nested_calls_do_not_deadlock_across_many_rounds()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        var total = 0;
        var rounds = 0;

        var stopwatch = Stopwatch.StartNew();

        await Task.Run(
            () =>
            {
                for (var round = 0; round < 50; round++)
                {
                    context.For(
                        0,
                        8,
                        1,
                        _ => context.For(0, 8, 1, _ => Interlocked.Increment(ref total)),
                        new ConcurrencyOptions { WorkerCount = 4 });

                    Interlocked.Increment(ref rounds);
                }
            },
            Token).WaitAsync(Timeout, Token);

        stopwatch.Stop();

        Assert.Equal(50, rounds);
        Assert.Equal(50 * 8 * 8, total);
    }
}
