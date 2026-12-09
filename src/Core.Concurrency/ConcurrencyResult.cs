// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed class ConcurrencyResult
{
    private static readonly IReadOnlyList<Exception> NoFailures = [];

    private readonly IReadOnlyList<Exception> _failures;

    public ConcurrencyResult(ConcurrencyStatus status, IReadOnlyList<Exception>? failures = null)
    {
        Status = status;
        _failures = failures ?? NoFailures;
    }

    public ConcurrencyStatus Status { get; }

    public bool IsCompleted => Status == ConcurrencyStatus.Completed;

    public IReadOnlyList<Exception> Failures => _failures;

    public Exception? FirstFailure => _failures.Count == 0 ? null : _failures[0];

    public static ConcurrencyResult Completed() => new(ConcurrencyStatus.Completed, NoFailures);

    public static ConcurrencyResult Aborted(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        return new ConcurrencyResult(ConcurrencyStatus.Aborted, [failure]);
    }

    public static ConcurrencyResult Collected(IReadOnlyList<Exception> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);
        return new ConcurrencyResult(ConcurrencyStatus.Faulted, failures);
    }

    public void ThrowIfFailed()
    {
        if (FirstFailure is { } failure)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
