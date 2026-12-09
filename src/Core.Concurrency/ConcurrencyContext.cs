// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed class ConcurrencyContext : IDisposable
{
    private const int FrontSpinCount = 2_000;

    private readonly WorkerPool _pool;
    private readonly object _stageGate = new();
    private readonly List<Action> _staged = [];
    private readonly List<Slot> _slots = [];

    private bool _disposed;

    private ConcurrencyContext(ConcurrencyConfiguration config, int workerCount)
    {
        Config = config;
        _pool = new WorkerPool(
            workerCount,
            config.WorkerStackBytes,
            config.PinToCpu,
            ThreadCount.ResolvePoolCap(config));
    }

    public ConcurrencyConfiguration Config { get; }

    public int WorkerCount => _pool.Count;

    internal IReadOnlyList<Thread> WorkerThreads => _pool.WorkerThreads;

    public long WorkerIndex => _pool.IndexOf(Thread.CurrentThread);

    public static ConcurrencyContext Create(ConcurrencyConfiguration? config = null)
    {
        var effective = config ?? ConcurrencyConfiguration.Default;
        var workerCount = ThreadCount.Resolve(effective);

        if (effective.WorkerStackBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(config),
                effective.WorkerStackBytes,
                "WorkerStackBytes must be positive; there is no implicit OS-default stack.");
        }

        return new ConcurrencyContext(effective, workerCount);
    }

    public SlotRegistration RegisterSlot<T>(Func<int, T> create, Action<T>? destroy = null)
    {
        ArgumentNullException.ThrowIfNull(create);
        ObjectDisposedException.ThrowIf(_disposed, this);

        var slot = new Slot(
            typeof(T).Name,
            _pool.SteadyStateCount,
            index => create(index),
            destroy is null ? null : value => destroy((T)value!));

        _slots.Add(slot);
        return new SlotRegistration(slot);
    }

    public T WorkerSlot<T>(SlotRegistration slot)
    {
        ArgumentNullException.ThrowIfNull(slot);

        var index = WorkerIndex;
        if (index < 0)
        {
            throw new InvalidOperationException(
                "WorkerSlot is only available on one of this context's worker threads.");
        }

        return (T)slot.Slot.Get((int)index)!;
    }

    public WorkerBufferPool<T> RegisterBufferPool<T>(int initialCapacity = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialCapacity);

        var workerCount = _pool.SteadyStateCount;
        var registration = RegisterSlot<Buffer<T>>(_ => new Buffer<T>(initialCapacity));
        return new WorkerBufferPool<T>(registration, initialCapacity, workerCount);
    }

    public Buffer<T> WorkerBuffer<T>(WorkerBufferPool<T> pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        return WorkerSlot<Buffer<T>>(pool.Registration);
    }

    public ConcurrencyResult For(long start, long end, long step, Action<long> body) =>
        For(start, end, step, body, ConcurrencyOptions.Default);

    public ConcurrencyResult For(long start, long end, long step, Action<long> body, ConcurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);

        var count = CountIndices(start, end, step);
        if (count == 0)
        {
            return ConcurrencyResult.Completed();
        }

        var wanted = (int)Math.Min(WantedWorkers(options), count);
        var workers = _pool.Rent(wanted);

        var participates = workers.Length < wanted;
        var front = options.AbortMode == AbortMode.Front && !options.CollectAllFailures;

        var partition = options.CollectAllFailures
            ? options.Partition
            : front
                ? WorkPartition.ClaimOne
                : options.Partition;

        var failures = new FailureRecord(options.CollectAllFailures);
        var draining = false;

        try
        {
            if (partition == WorkPartition.ClaimOne)
            {
                var cursor = new ClaimCursor(start, count, step);

                foreach (var worker in workers)
                {
                    worker.Dispatch(new Wave.Claim(cursor, body, failures, options.AbortAction));
                }

                if (participates)
                {
                    new Wave.Claim(cursor, body, failures, options.AbortAction).Run();
                }
            }
            else if (partition == WorkPartition.ClaimChunk)
            {
                var chunkSize = Math.Max(1, options.ClaimChunkSize);
                var cursor = new ChunkCursor(start, count, step);

                foreach (var worker in workers)
                {
                    worker.Dispatch(new Wave.ClaimChunk(cursor, chunkSize, body, failures, options.AbortAction));
                }

                if (participates)
                {
                    new Wave.ClaimChunk(cursor, chunkSize, body, failures, options.AbortAction).Run();
                }
            }
            else
            {
                RunSlices(workers, participates, start, end, count, step, body, failures, options.AbortAction);
            }

            if (front)
            {
                _pool.BeginDrain(workers.Length);
                draining = true;

                WaitFront(workers, failures);

                if (AllDone(workers) || failures.FirstFailureIndex is { } index && index != start)
                {
                    WaitAll(workers);
                }

                RunPostAbort(options, failures);
                return failures.ToResult();
            }

            WaitAll(workers);

            if (!failures.ShouldKeepGoing)
            {
                RunPostAbort(options, failures);
            }

            return failures.ToResult();
        }
        finally
        {
            if (draining)
            {
                ThreadPool.UnsafeQueueUserWorkItem(static state =>
                {
                    var continuation = (DrainContinuation)state!;
                    WaitAll(continuation.Workers);
                    continuation.Record.Dispose();
                    continuation.Pool.EndDrain(continuation.Workers.Length);
                    continuation.Pool.Return(continuation.Workers);
                }, new DrainContinuation(_pool, workers, failures));
            }
            else
            {
                _pool.Return(workers);
            }
        }
    }

    private static void WaitFront(Worker[] workers, FailureRecord failures)
    {
        for (var spin = 0; spin < FrontSpinCount; spin++)
        {
            if (!failures.ShouldKeepGoing || AllDone(workers))
            {
                return;
            }

            Thread.SpinWait(1);
        }

        var handles = new WaitHandle[workers.Length + 1];
        for (var index = 0; index < workers.Length; index++)
        {
            handles[index] = workers[index].DoneHandle;
        }

        handles[workers.Length] = failures.FailedHandle;

        while (true)
        {
            if (!failures.ShouldKeepGoing || AllDone(workers))
            {
                return;
            }

            _ = WaitHandle.WaitAny(handles);
        }
    }

    private static bool AllDone(Worker[] workers)
    {
        foreach (var worker in workers)
        {
            if (!worker.IsDone)
            {
                return false;
            }
        }

        return true;
    }

    public ConcurrencyResult For<TState>(long start, long end, long step, TState state, Action<long, TState> body) =>
        For(start, end, step, state, body, ConcurrencyOptions.Default);

    public ConcurrencyResult For<TState>(
        long start,
        long end,
        long step,
        TState state,
        Action<long, TState> body,
        ConcurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(body);

        return For(start, end, step, index => body(index, state), options);
    }

    public void Submit(Action task)
    {
        ArgumentNullException.ThrowIfNull(task);
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_stageGate)
        {
            _staged.Add(task);
        }
    }

    public void SubmitBatch(ReadOnlySpan<Action> tasks)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_stageGate)
        {
            foreach (var task in tasks)
            {
                ArgumentNullException.ThrowIfNull(task);
                _staged.Add(task);
            }
        }
    }

    public ConcurrencyResult DispatchAndWait()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Action[] tasks;

        lock (_stageGate)
        {
            if (_staged.Count == 0)
            {
                return ConcurrencyResult.Completed();
            }

            tasks = [.. _staged];
            _staged.Clear();
        }

        var wanted = Math.Min(WantedWorkers(ConcurrencyOptions.Default), tasks.Length);
        var workers = _pool.Rent(wanted);
        var callerParticipates = workers.Length < wanted;

        try
        {
            var failures = new FailureRecord(collectAll: true);
            DispatchTasks(tasks, failures, workers, callerParticipates);
            WaitAll(workers);

            return failures.ToResult();
        }
        finally
        {
            _pool.Return(workers);
        }
    }

    public ConcurrencyResult Run(Action task) => Run(task, ConcurrencyOptions.Default);

    public ConcurrencyResult Run(Action task, ConcurrencyOptions options)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(options);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _ = WantedWorkers(options);

        var rented = _pool.Rent(1);

        if (rented.Length == 0)
        {
            return RunOnCaller(task, options);
        }

        var worker = rented[0];

        try
        {
            var failures = new FailureRecord(options.CollectAllFailures);
            worker.Dispatch(new Wave.Tasks([task], 0, 1, failures));
            worker.WaitDone();

            if (!failures.ShouldKeepGoing)
            {
                RunPostAbort(options, failures);
            }

            return failures.ToResult();
        }
        finally
        {
            _pool.Return([worker]);
        }
    }

    private static ConcurrencyResult RunOnCaller(Action task, ConcurrencyOptions options)
    {
        var failures = new FailureRecord(options.CollectAllFailures);
        new Wave.Tasks([task], 0, 1, failures).Run();

        if (!failures.ShouldKeepGoing)
        {
            RunPostAbort(options, failures);
        }

        return failures.ToResult();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _pool.Dispose();

        foreach (var slot in _slots)
        {
            slot.DisposeValues();
        }

        _slots.Clear();

        lock (_stageGate)
        {
            _staged.Clear();
        }
    }

    private static long CountIndices(long start, long end, long step)
    {
        if (end <= start)
        {
            return 0;
        }

        var span = (Int128)end - start;
        var count = (span + step - 1) / step;
        return count > long.MaxValue ? long.MaxValue : (long)count;
    }

    private static long SliceBoundary(long start, long ordinal, long step, long end)
    {
        var boundary = (Int128)start + ((Int128)ordinal * step);
        return boundary >= end ? end : (long)boundary;
    }

    private static void RunSlices(
        Worker[] workers,
        bool callerParticipates,
        long start,
        long end,
        long count,
        long step,
        Action<long> body,
        FailureRecord failures,
        Action<Exception>? abortAction)
    {
        var participants = workers.Length + (callerParticipates ? 1 : 0);
        var baseSize = count / participants;
        var remainder = count % participants;

        var cursor = 0L;
        for (var index = 0; index < workers.Length; index++)
        {
            var size = baseSize + (index < remainder ? 1 : 0);

            var sliceStart = SliceBoundary(start, cursor, step, end);
            var sliceEnd = SliceBoundary(start, cursor + size, step, end);
            workers[index].Dispatch(new Wave.Slice(sliceStart, sliceEnd, step, body, failures, abortAction));
            cursor += size;
        }

        if (callerParticipates)
        {
            var callerSize = baseSize + (workers.Length < remainder ? 1 : 0);
            var sliceStart = SliceBoundary(start, cursor, step, end);
            var sliceEnd = SliceBoundary(start, cursor + callerSize, step, end);
            new Wave.Slice(sliceStart, sliceEnd, step, body, failures, abortAction).Run();
        }
    }

    private static void DispatchTasks(Action[] tasks, FailureRecord failures, Worker[] workers, bool callerParticipates)
    {
        var participants = workers.Length + (callerParticipates ? 1 : 0);
        var baseSize = tasks.Length / participants;
        var remainder = tasks.Length % participants;

        var cursor = 0;
        for (var index = 0; index < workers.Length; index++)
        {
            var size = baseSize + (index < remainder ? 1 : 0);

            workers[index].Dispatch(new Wave.Tasks(tasks, cursor, cursor + size, failures));
            cursor += size;
        }

        if (callerParticipates)
        {
            var callerSize = baseSize + (workers.Length < remainder ? 1 : 0);
            new Wave.Tasks(tasks, cursor, cursor + callerSize, failures).Run();
        }
    }

    private static void WaitAll(Worker[] workers)
    {
        foreach (var worker in workers)
        {
            worker.WaitDone();
        }
    }

    private int WantedWorkers(ConcurrencyOptions options)
    {
        if (options.WorkerCount is { } requested)
        {
            if (requested is < ConcurrencyConfiguration.MinimumWorkerCount or > ConcurrencyConfiguration.MaximumWorkerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    requested,
                    $"The per-call worker count must be between {ConcurrencyConfiguration.MinimumWorkerCount} and {ConcurrencyConfiguration.MaximumWorkerCount}.");
            }

            return requested;
        }

        return _pool.SteadyStateCount;
    }

    private static void RunPostAbort(ConcurrencyOptions options, FailureRecord failures)
    {
        if (options.AbortAction is { } abort && failures.FirstFailure is { } failure)
        {
            Body.InvokeAbort(abort, failure);
        }
    }

    private sealed record DrainContinuation(WorkerPool Pool, Worker[] Workers, FailureRecord Record);
}
