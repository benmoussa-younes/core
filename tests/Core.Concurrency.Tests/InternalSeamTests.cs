// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency.Tests;

public sealed class InternalSeamTests
{
    [Fact]
    public void Disposing_a_worker_twice_is_idempotent()
    {
        var worker = new Worker(index: 0, stackBytes: 256 * 1024);
        worker.Start();

        worker.Dispose();

        worker.Dispose();

        Assert.False(worker.Thread.IsAlive);
    }

    [Fact]
    public void Disposing_a_pool_twice_is_idempotent()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024);

        pool.Dispose();
        pool.Dispose();

        Assert.All(pool.WorkerThreads, thread => Assert.False(thread.IsAlive));
    }

    [Fact]
    public void Returning_workers_after_the_pool_is_disposed_is_a_no_op()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024);
        var rented = pool.Rent(1);

        pool.Dispose();

        pool.Return(rented);

        Assert.Equal(2, pool.Count);
    }

    [Fact]
    public void Growing_a_slot_to_a_length_it_already_has_keeps_the_same_array()
    {
        var slot = new Slot("test", initialCount: 2, create: _ => null, destroy: null);

        var grown = slot.GrowToFit(5);

        Assert.Equal(5, grown.Length);

        Assert.Same(grown, slot.GrowToFit(3));
        Assert.Same(grown, slot.GrowToFit(5));
    }

    [Fact]
    public void An_empty_slice_runs_no_body()
    {
        var failures = new FailureRecord(collectAll: false);
        var ran = 0;

        new Wave.Slice(
            start: 0,
            end: 0,
            step: 1,
            body: _ => Interlocked.Increment(ref ran),
            failures: failures,
            abortAction: null).Run();

        Assert.Equal(0, ran);
        Assert.True(failures.ShouldKeepGoing);
    }

    [Fact]
    public void The_pool_never_shrinks_below_its_steady_state()
    {
        var pool = new WorkerPool(initialCount: 3, stackBytes: 256 * 1024, maximumSize: 6);

        var grown = pool.Rent(6);
        Assert.Equal(3, pool.SteadyStateCount);
        Assert.Equal(6, pool.Count);

        pool.Return(grown);

        Assert.Equal(6, pool.Count);

        pool.Dispose();
    }

    [Fact]
    public void The_pool_reports_the_ceiling_it_was_created_with()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024, maximumSize: 4);

        Assert.Equal(4, pool.MaximumSize);
        pool.Dispose();
    }

    [Fact]
    public void Rent_never_creates_past_the_ceiling()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024, maximumSize: 3);

        var rented = pool.Rent(10);

        Assert.Equal(3, rented.Length);
        Assert.Equal(3, pool.Count);

        pool.Dispose();
    }

    [Fact]
    public void A_draining_worker_is_not_replaced_past_the_ceiling()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024, maximumSize: 4);

        var first = pool.Rent(2);
        pool.BeginDrain(first.Length);

        var second = pool.Rent(4);
        Assert.Equal(2, second.Length);
        Assert.Equal(4, pool.Count);
        Assert.Equal(2, pool.DrainingCount);

        pool.EndDrain(first.Length);
        pool.Return(first);
        pool.Return(second);

        Assert.Equal(0, pool.DrainingCount);
        var third = pool.Rent(10);
        Assert.Equal(4, third.Length);

        pool.Dispose();
    }

    [Fact]
    public void The_idle_stack_grows_past_its_initial_capacity()
    {
        var pool = new WorkerPool(initialCount: 2, stackBytes: 256 * 1024, maximumSize: 40);

        var rented = pool.Rent(40);
        Assert.Equal(40, rented.Length);

        pool.Return(rented);

        var again = pool.Rent(40);
        Assert.Equal(40, again.Length);
        Assert.Equal(40, pool.Count);

        pool.Dispose();
    }

    [Fact]
    public void Disposing_a_failure_record_is_idempotent_enough_for_the_front_path()
    {
        var record = new FailureRecord(collectAll: false);

        record.Record(3, new InvalidOperationException("i3"));

        Assert.False(record.ShouldKeepGoing);
        Assert.Equal("i3", record.FirstFailure!.Message);
        Assert.True(record.Failed.IsSet);

        record.Dispose();
    }

    [Fact]
    public void A_collect_all_record_never_raises_the_front_signal()
    {
        var record = new FailureRecord(collectAll: true);

        record.Record(1, new InvalidOperationException("i1"));

        Assert.True(record.ShouldKeepGoing);
        Assert.False(record.Failed.IsSet);

        record.Dispose();
    }
}
