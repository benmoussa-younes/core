// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal sealed class WorkerPool : IDisposable
{
    internal static readonly TimeSpan DisposeBudget = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly List<Worker> _all = [];
    private readonly int _stackBytes;
    private readonly bool _pinToCpu;
    private readonly int _maximumSize;

    private Worker[] _idle = new Worker[16];
    private int _idleCount;

    private int _draining;

    private readonly ManualResetEventSlim _drained = new(true);

    private Worker[] _snapshot = [];

    private bool _disposed;

    internal WorkerPool(int initialCount, int stackBytes, bool pinToCpu = false, int maximumSize = ConcurrencyConfiguration.MaximumWorkerCount)
    {
        _stackBytes = stackBytes;
        _pinToCpu = pinToCpu;
        _maximumSize = Math.Max(maximumSize, initialCount);
        SteadyStateCount = initialCount;

        for (var index = 0; index < initialCount; index++)
        {
            PushIdle(CreateWorker());
        }
    }

    internal int SteadyStateCount { get; }

    internal int MaximumSize => _maximumSize;

    internal int Count
    {
        get
        {
            lock (_gate)
            {
                return _all.Count;
            }
        }
    }

    internal IReadOnlyList<Thread> WorkerThreads
    {
        get
        {
            lock (_gate)
            {
                return [.. _all.Select(worker => worker.Thread)];
            }
        }
    }

    internal long IndexOf(Thread thread)
    {
        var snapshot = Volatile.Read(ref _snapshot);

        for (var index = 0; index < snapshot.Length; index++)
        {
            if (ReferenceEquals(snapshot[index].Thread, thread))
            {
                return snapshot[index].Index;
            }
        }

        return -1;
    }

    internal Worker[] Rent(int wanted)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var canCreate = Math.Max(0, _maximumSize - _all.Count);
            var target = Math.Min(wanted, _idleCount + canCreate);
            while (_idleCount < target)
            {
                PushIdle(CreateWorker());
            }

            var count = Math.Min(wanted, _idleCount);
            var rented = new Worker[count];

            for (var offset = 0; offset < count; offset++)
            {
                rented[offset] = _idle[--_idleCount];
            }

            return rented;
        }
    }

    internal int DrainingCount
    {
        get
        {
            lock (_gate)
            {
                return _draining;
            }
        }
    }

    internal void Return(Worker[] workers)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            foreach (var worker in workers)
            {
                PushIdle(worker);
            }
        }
    }

    internal void BeginDrain(int count)
    {
        lock (_gate)
        {
            if (_draining == 0)
            {
                _drained.Reset();
            }

            _draining += count;
        }
    }

    internal void EndDrain(int count)
    {
        lock (_gate)
        {
            _draining -= count;

            if (_draining == 0)
            {
                _drained.Set();
            }
        }
    }

    public void Dispose()
    {
        var deadline = Environment.TickCount64 + (long)DisposeBudget.TotalMilliseconds;

        while (true)
        {
            lock (_gate)
            {
                if (_draining == 0)
                {
                    break;
                }
            }

            if (!_drained.Wait(Remaining(deadline)))
            {
                break;
            }
        }

        Worker[] all;

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            all = [.. _all];
            _idleCount = 0;
        }

        foreach (var worker in all)
        {
            worker.Dispose(Remaining(deadline));
        }

        _drained.Dispose();
    }

    private static TimeSpan Remaining(long deadline) =>
        TimeSpan.FromMilliseconds(Math.Max(0, deadline - Environment.TickCount64));

    private void PushIdle(Worker worker)
    {
        if (_idleCount == _idle.Length)
        {
            Array.Resize(ref _idle, _idle.Length * 2);
        }

        _idle[_idleCount++] = worker;
    }

    private Worker CreateWorker()
    {
        var worker = new Worker(_all.Count, _stackBytes, _pinToCpu);
        _all.Add(worker);

        if (_all.Count != _snapshot.Length)
        {
            Volatile.Write(ref _snapshot, [.. _all]);
        }

        worker.Start();
        return worker;
    }
}
