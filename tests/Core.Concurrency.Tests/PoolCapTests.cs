// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Concurrency.Platform.Linux;

namespace Core.Concurrency.Tests;

public sealed class PoolCapTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static int PhysicalCeiling => ProcessorTopology.PhysicalCoreCount();

    private static int LogicalCeiling => ProcessorTopology.LogicalProcessorCount();

    [Fact]
    public void A_cpu_bound_ceiling_is_the_physical_core_count_not_the_logical()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        Assert.True(PhysicalCeiling <= LogicalCeiling);

        var result = context.For(
            0,
            ConcurrencyConfiguration.MaximumWorkerCount + 64,
            1,
            _ => { },
            new ConcurrencyOptions { WorkerCount = ConcurrencyConfiguration.MaximumWorkerCount, Partition = WorkPartition.ClaimChunk });

        Assert.True(result.IsCompleted);
        Assert.Equal(PhysicalCeiling, context.WorkerCount);
    }

    [Fact]
    public void The_cpu_and_io_ceilings_differ_exactly_as_the_rule_says()
    {
        Assert.Equal(PhysicalCeiling, ThreadCount.ResolvePoolCap(new ConcurrencyConfiguration { Workload = WorkloadKind.CpuBound }));
        Assert.Equal(LogicalCeiling, ThreadCount.ResolvePoolCap(new ConcurrencyConfiguration { Workload = WorkloadKind.IoBound }));

        Assert.Equal(LogicalCeiling, ThreadCount.ResolvePoolCap(new ConcurrencyConfiguration { AllowOversubscribe = true }));

        if (LogicalCeiling > PhysicalCeiling)
        {
            Assert.True(
                ThreadCount.ResolvePoolCap(new ConcurrencyConfiguration { Workload = WorkloadKind.IoBound })
                    > ThreadCount.ResolvePoolCap(new ConcurrencyConfiguration { Workload = WorkloadKind.CpuBound }));
        }
    }

    [Fact]
    public void A_nested_8x8_cpu_call_uses_at_most_the_physical_ceiling_of_threads()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        var ran = 0;

        RunWithTimeout(
            () => context.For(
                0,
                8,
                1,
                _ => context.For(0, 8, 1, _ => Interlocked.Increment(ref ran), new ConcurrencyOptions { WorkerCount = 8 }),
                new ConcurrencyOptions { WorkerCount = 8 }),
            TimeSpan.FromSeconds(30));

        Assert.Equal(8 * 8, ran);

        Assert.Equal(PhysicalCeiling, context.WorkerCount);
        AssertCeilingHolds(context.WorkerThreads, PhysicalCeiling);
    }

    [Fact]
    public void A_nested_16x16_cpu_call_uses_at_most_the_physical_ceiling_of_threads()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        var ran = 0;

        RunWithTimeout(
            () => context.For(
                0,
                16,
                1,
                _ => context.For(0, 16, 1, _ => Interlocked.Increment(ref ran), new ConcurrencyOptions { WorkerCount = 16 }),
                new ConcurrencyOptions { WorkerCount = 16 }),
            TimeSpan.FromSeconds(30));

        Assert.Equal(16 * 16, ran);
        AssertCeilingHolds(context.WorkerThreads, PhysicalCeiling);
    }

    [Fact]
    public void A_nested_io_call_shares_the_logical_ceiling_and_never_multiplies_it()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            Workload = WorkloadKind.IoBound,
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        var ran = 0;

        RunWithTimeout(
            () => context.For(
                0,
                16,
                1,
                _ => context.For(0, 16, 1, _ => Interlocked.Increment(ref ran), new ConcurrencyOptions { WorkerCount = 16 }),
                new ConcurrencyOptions { WorkerCount = 16 }),
            TimeSpan.FromSeconds(30));

        Assert.Equal(16 * 16, ran);
        AssertCeilingHolds(context.WorkerThreads, LogicalCeiling);
    }

    [Fact]
    public void A_nested_8x8_call_reports_the_lowest_index_failure_at_the_ceiling()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        var innerFailure = string.Empty;

        RunWithTimeout(
            () => context.For(
                0,
                8,
                1,
                _ =>
                {
                    var inner = context.For(
                        0,
                        64,
                        1,
                        index =>
                        {
                            if (index < 2)
                            {
                                throw new InvalidOperationException($"i{index}");
                            }
                        },
                        new ConcurrencyOptions { WorkerCount = 8 });

                    if (innerFailure.Length == 0)
                    {
                        innerFailure = inner.FirstFailure?.Message ?? string.Empty;
                    }
                },
                new ConcurrencyOptions { WorkerCount = 8 }),
            TimeSpan.FromSeconds(30));

        Assert.Equal("i0", innerFailure);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    [Fact]
    public void A_nested_claim_one_call_participates_inline_at_the_ceiling()
    {
        using var context = CreateAtCeiling();

        var ran = 0;

        RunWithTimeout(
            () =>
            {
                var outer = context.For(
                    0,
                    1,
                    1,
                    _ =>
                    {
                        var inner = context.For(
                            0,
                            600,
                            1,
                            _ => Interlocked.Increment(ref ran),
                            new ConcurrencyOptions { Partition = WorkPartition.ClaimOne, WorkerCount = ConcurrencyConfiguration.MaximumWorkerCount });

                        Assert.True(inner.IsCompleted);
                    },
                    new ConcurrencyOptions { WorkerCount = 1, Partition = WorkPartition.ClaimOne });

                Assert.True(outer.IsCompleted);
            },
            TimeSpan.FromSeconds(30));

        Assert.Equal(600, ran);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    [Fact]
    public void A_nested_task_barrier_participates_inline_at_the_ceiling()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        var ran = 0;
        var depth = PhysicalCeiling + 4;

        RunWithTimeout(
            () =>
            {
                void Recurse(int remaining)
                {
                    context.Run(
                        () =>
                        {
                            if (remaining > 0)
                            {
                                Recurse(remaining - 1);
                                return;
                            }

                            for (var task = 0; task < 16; task++)
                            {
                                context.Submit(() => Interlocked.Increment(ref ran));
                            }

                            var inner = context.DispatchAndWait();
                            Assert.True(inner.IsCompleted);
                        },
                        new ConcurrencyOptions());
                }

                Recurse(depth);
            },
            TimeSpan.FromSeconds(30));

        Assert.Equal(16, ran);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    [Fact]
    public void A_nested_run_participates_inline_at_the_ceiling()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        var ran = 0;
        var depth = PhysicalCeiling + 8;

        RunWithTimeout(
            () =>
            {
                void Recurse(int remaining)
                {
                    var result = context.Run(
                        () =>
                        {
                            if (remaining == 0)
                            {
                                Interlocked.Increment(ref ran);
                                return;
                            }

                            Recurse(remaining - 1);
                        },
                        new ConcurrencyOptions());

                    Assert.True(result.IsCompleted);
                }

                Recurse(depth);
            },
            TimeSpan.FromSeconds(30));

        Assert.Equal(1, ran);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    [Fact]
    public void A_participating_run_reports_its_failure()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        var abortCalls = 0;
        var failures = 0;
        var depth = PhysicalCeiling + 8;

        RunWithTimeout(
            () =>
            {
                void Recurse(int remaining)
                {
                    var result = context.Run(
                        () =>
                        {
                            if (remaining == 0)
                            {
                                throw new InvalidOperationException("inline");
                            }

                            Recurse(remaining - 1);
                        },
                        new ConcurrencyOptions { AbortAction = _ => Interlocked.Increment(ref abortCalls) });

                    if (!result.IsCompleted)
                    {
                        Interlocked.Increment(ref failures);
                        return;
                    }

                    Assert.True(result.IsCompleted);
                }

                Recurse(depth);
            },
            TimeSpan.FromSeconds(30));

        Assert.Equal(1, failures);
        Assert.True(abortCalls >= 1, $"abort ran {abortCalls} times");
    }

    [Fact]
    public void A_nested_for_keeps_the_lowest_index_failure_at_the_ceiling()
    {
        using var context = CreateAtCeiling();

        var innerFailure = string.Empty;

        RunWithTimeout(
            () =>
            {
                var outer = context.For(
                    0,
                    1,
                    1,
                    _ =>
                    {
                        var inner = context.For(
                            0,
                            600,
                            1,
                            index =>
                            {
                                if (index < 2)
                                {
                                    throw new InvalidOperationException($"i{index}");
                                }
                            },
                            new ConcurrencyOptions { Partition = WorkPartition.ClaimOne, WorkerCount = ConcurrencyConfiguration.MaximumWorkerCount });

                        innerFailure = inner.FirstFailure?.Message ?? string.Empty;
                    },
                    new ConcurrencyOptions { WorkerCount = 1, Partition = WorkPartition.ClaimOne });

                Assert.True(outer.IsCompleted);
            },
            TimeSpan.FromSeconds(30));

        Assert.Equal("i0", innerFailure);
    }

    [Fact]
    public void The_pool_never_passes_its_physical_ceiling()
    {
        using var context = CreateAtCeiling();

        Assert.Equal(PhysicalCeiling, context.WorkerCount);

        var result = context.For(0, ConcurrencyConfiguration.MaximumWorkerCount + 50, 1, _ => { });

        Assert.True(result.IsCompleted);
        Assert.Equal(PhysicalCeiling, context.WorkerCount);
    }

    [Fact]
    public void An_explicit_pool_cap_is_honoured_and_bounds_nesting()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            MaximumPoolSize = 3,
            WorkerStackBytes = 1024 * 1024,
        });

        var ran = 0;

        RunWithTimeout(
            () => context.For(
                0,
                8,
                1,
                _ => context.For(0, 8, 1, _ => Interlocked.Increment(ref ran), new ConcurrencyOptions { WorkerCount = 8 }),
                new ConcurrencyOptions { WorkerCount = 8 }),
            TimeSpan.FromSeconds(30));

        Assert.Equal(64, ran);
        Assert.True(context.WorkerCount <= 3, $"pool holds {context.WorkerCount}");
        AssertCeilingHolds(context.WorkerThreads, ceiling: 3);
    }

    [Fact]
    public void A_static_slice_call_participates_inline_at_the_ceiling()
    {
        using var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 2, WorkerStackBytes = 1024 * 1024 });

        var visits = new System.Collections.Concurrent.ConcurrentDictionary<long, int>();
        var total = 0;

        RunWithTimeout(
            () => context.For(
                0,
                8,
                1,
                _ => context.For(
                    0,
                    16,
                    1,
                    index =>
                    {
                        visits.AddOrUpdate(context.WorkerIndex, 1, (_, current) => current + 1);
                        Interlocked.Increment(ref total);
                    },
                    new ConcurrencyOptions { WorkerCount = 16, Partition = WorkPartition.StaticChunks }),
                new ConcurrencyOptions { WorkerCount = 8, Partition = WorkPartition.StaticChunks }),
            TimeSpan.FromSeconds(30));

        Assert.Equal(8 * 16, total);

        Assert.Contains(visits.Keys, index => index >= 0);
        Assert.True(context.WorkerCount <= PhysicalCeiling, $"pool holds {context.WorkerCount}");
    }

    private static ConcurrencyContext CreateAtCeiling()
    {
        var context = ConcurrencyContext.Create(new ConcurrencyConfiguration
        {
            WorkerCount = 2,
            WorkerStackBytes = 1024 * 1024,
        });

        context.For(
            0,
            ConcurrencyConfiguration.MaximumWorkerCount,
            1,
            _ => { },
            new ConcurrencyOptions { WorkerCount = ConcurrencyConfiguration.MaximumWorkerCount, Partition = WorkPartition.ClaimChunk });

        return context;
    }

    private static void RunWithTimeout(Action body, TimeSpan timeout)
    {
        var task = Task.Run(body, Token);

        try
        {
            task.Wait(timeout, Token);
        }
        catch (AggregateException exception)
        {
            throw exception.InnerExceptions.Count == 1 ? exception.InnerExceptions[0] : exception;
        }
    }

    private static void AssertCeilingHolds(IReadOnlyList<Thread> workers, int ceiling)
    {
        Assert.True(workers.Count <= ceiling, $"context holds {workers.Count} worker threads, ceiling {ceiling}");

        var workerThreads = CountWorkerNamedThreads();
        if (workerThreads < 0)
        {
            return;
        }

        Assert.True(
            workerThreads <= ceiling,
            $"process has {workerThreads} Core.Concurrency.Worker threads; ceiling {ceiling}");
    }

    private static int CountWorkerNamedThreads()
    {
        try
        {
            var count = 0;

            foreach (var task in Directory.EnumerateDirectories("/proc/self/task"))
            {
                var comm = Path.Combine(task, "comm");

                string name;
                try
                {
                    name = File.ReadAllText(comm).Trim();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (name.StartsWith("Core.Concurrency.Worker", StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return -1;
        }
    }
}
