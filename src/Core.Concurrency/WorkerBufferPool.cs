// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed class WorkerBufferPool<T> : IDisposable
{
    private readonly SlotRegistration _slot;

    internal WorkerBufferPool(SlotRegistration slot, int initialCapacity, int workerCount)
    {
        _slot = slot;
        InitialCapacity = initialCapacity;
        WorkerCount = workerCount;
    }

    public int InitialCapacity { get; }

    public int WorkerCount { get; }

    internal SlotRegistration Registration => _slot;

    public void Dispose()
    {
    }
}
