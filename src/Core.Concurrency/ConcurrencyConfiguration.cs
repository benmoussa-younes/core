// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed record ConcurrencyConfiguration
{
    public int? WorkerCount { get; init; }

    public bool AllowOversubscribe { get; init; }

    public WorkloadKind Workload { get; init; } = WorkloadKind.Unknown;

    public int WorkerStackBytes { get; init; } = DefaultWorkerStackBytes;

    public bool PinToCpu { get; init; }

    public const int DefaultWorkerStackBytes = 32 * 1024 * 1024;

    public const int MinimumWorkerCount = 1;

    public const int MaximumWorkerCount = 256;

    public int? MaximumPoolSize { get; init; }

    public static ConcurrencyConfiguration Default { get; } = new();
}
