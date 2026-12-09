// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed record ConcurrencyOptions
{
    public WorkPartition Partition { get; init; } = WorkPartition.ClaimChunk;

    public int ClaimChunkSize { get; init; } = DefaultClaimChunkSize;

    public const int DefaultClaimChunkSize = 64;

    public AbortMode AbortMode { get; init; } = AbortMode.Drain;

    public bool CollectAllFailures { get; init; }

    public Action<Exception>? AbortAction { get; init; }

    public int? WorkerCount { get; init; }

    public static ConcurrencyOptions Default { get; } = new();
}
