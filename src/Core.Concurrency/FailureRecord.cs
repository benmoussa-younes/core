// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal sealed class FailureRecord : IDisposable
{
    private readonly List<Failure> _failures = [];
    private readonly object _sync = new();
    private readonly ManualResetEventSlim _failed = new(false);

    private volatile int _stopped;

    internal FailureRecord(bool collectAll)
    {
        CollectAll = collectAll;
    }

    internal bool CollectAll { get; }

    internal ManualResetEventSlim Failed => _failed;

    internal WaitHandle FailedHandle => _failed.WaitHandle;

    public void Dispose() => _failed.Dispose();

    internal bool ShouldKeepGoing => _stopped == 0;

    internal IReadOnlyList<Exception> Failures
    {
        get
        {
            lock (_sync)
            {
                return [.. _failures.OrderBy(failure => failure.Index).Select(failure => failure.Exception)];
            }
        }
    }

    internal Exception? FirstFailure
    {
        get
        {
            lock (_sync)
            {
                Exception? lowest = null;
                var lowestIndex = long.MaxValue;

                foreach (var failure in _failures)
                {
                    if (failure.Index < lowestIndex)
                    {
                        lowestIndex = failure.Index;
                        lowest = failure.Exception;
                    }
                }

                return lowest;
            }
        }
    }

    internal long? FirstFailureIndex
    {
        get
        {
            lock (_sync)
            {
                long? lowest = null;

                foreach (var failure in _failures)
                {
                    if (lowest is null || failure.Index < lowest)
                    {
                        lowest = failure.Index;
                    }
                }

                return lowest;
            }
        }
    }

    internal void Record(long index, Exception failure)
    {
        lock (_sync)
        {
            _failures.Add(new Failure(index, failure));
        }

        if (!CollectAll)
        {
            Interlocked.Exchange(ref _stopped, 1);

            _failed.Set();
        }
    }

    internal ConcurrencyResult ToResult()
    {
        if (Failures.Count == 0)
        {
            return ConcurrencyResult.Completed();
        }

        return CollectAll
            ? ConcurrencyResult.Collected(Failures)
            : ConcurrencyResult.Aborted(FirstFailure!);
    }

    private readonly record struct Failure(long Index, Exception Exception);
}
