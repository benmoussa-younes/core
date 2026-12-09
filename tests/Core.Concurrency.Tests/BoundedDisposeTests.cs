// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency.Tests;

public sealed class BoundedDisposeTests
{
    private static readonly TimeSpan Budget = WorkerPool.DisposeBudget;

    [Fact]
    public void Disposing_a_pool_whose_worker_blocks_returns_within_the_budget()
    {
        var token = TestContext.Current.CancellationToken;
        var pool = new WorkerPool(initialCount: 1, stackBytes: 256 * 1024);
        var worker = pool.Rent(1).Single();

        using var gate = new ManualResetEventSlim(false);
        using var started = new ManualResetEventSlim(false);
        using var failures = new FailureRecord(collectAll: false);
        worker.Dispatch(new Wave.Tasks([() =>
        {
            started.Set();
            gate.Wait(token);
        }], 0, 1, failures));

        Assert.True(started.Wait(TimeSpan.FromSeconds(10), token), "the body never started");

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        pool.Dispose();
        stopwatch.Stop();

        Assert.True(
            stopwatch.Elapsed <= (2 * Budget) + TimeSpan.FromSeconds(2),
            $"Dispose took {stopwatch.Elapsed}, beyond the budget");

        gate.Set();
        Assert.True(worker.Thread.Join(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void A_bounded_worker_dispose_joins_a_stopped_worker()
    {
        var worker = new Worker(index: 0, stackBytes: 256 * 1024);
        worker.Start();

        Assert.True(worker.Dispose(TimeSpan.FromSeconds(1)));
        Assert.False(worker.Thread.IsAlive);
    }

    [Fact]
    public void A_normal_dispose_stays_immediate()
    {
        var context = ConcurrencyContext.Create(new ConcurrencyConfiguration { WorkerCount = 4 });

        context.For(0, 100, 1, _ => { });

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        context.Dispose();
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Dispose took {stopwatch.Elapsed}");
    }
}
