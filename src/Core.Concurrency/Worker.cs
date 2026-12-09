// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal sealed class Worker : IDisposable
{
    private const int SpinCount = 2_000;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new(false);
    private readonly ManualResetEventSlim _done = new(false);

    private volatile Wave? _wave;
    private volatile bool _stopping;

    private bool _disposed;

    private bool _joined;

    internal Worker(int index, int stackBytes, bool pinToCpu = false)
    {
        Index = index;
        PinToCpu = pinToCpu;
        _thread = new Thread(Run, stackBytes)
        {
            IsBackground = true,
            Name = $"Core.Concurrency.Worker[{index}]",
        };
    }

    internal int Index { get; }

    internal bool PinToCpu { get; }

    internal Thread Thread => _thread;

    internal void Start() => _thread.Start();

    internal void Dispatch(Wave wave)
    {
        _done.Reset();
        _wave = wave;
        _ready.Set();
    }

    internal bool IsDone => _done.IsSet;

    internal WaitHandle DoneHandle => _done.WaitHandle;

    internal void WaitDone()
    {
        for (var spin = 0; spin < SpinCount; spin++)
        {
            if (_done.IsSet)
            {
                return;
            }

            Thread.SpinWait(1);
        }

        _done.Wait();
    }

    public void Dispose() => Dispose(Timeout.InfiniteTimeSpan);

    public bool Dispose(TimeSpan timeout)
    {
        if (_disposed)
        {
            return _joined;
        }

        _disposed = true;
        _stopping = true;
        _ready.Set();
        _joined = _thread.Join(timeout);
        if (!_joined)
        {
            return false;
        }

        _ready.Dispose();
        _done.Dispose();
        return true;
    }

    private void Run()
    {
        if (PinToCpu)
        {
            _ = Platform.Linux.ProcessorTopology.PinCurrentThread(Index);
        }

        while (true)
        {
            var seen = false;
            for (var spin = 0; spin < SpinCount; spin++)
            {
                if (_ready.IsSet)
                {
                    seen = true;
                    break;
                }

                Thread.SpinWait(1);
            }

            if (!seen)
            {
                _ready.Wait();
            }

            if (_stopping)
            {
                return;
            }

            var wave = _wave!;
            _wave = null;
            _ready.Reset();

            wave.Run();

            _done.Set();
        }
    }
}
