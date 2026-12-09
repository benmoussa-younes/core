// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public static class ThreadCount
{
    public static int Resolve(ConcurrencyConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (config.WorkerCount is { } explicitCount)
        {
            if (explicitCount is < ConcurrencyConfiguration.MinimumWorkerCount or > ConcurrencyConfiguration.MaximumWorkerCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(config),
                    explicitCount,
                    $"The explicit worker count must be between {ConcurrencyConfiguration.MinimumWorkerCount} and {ConcurrencyConfiguration.MaximumWorkerCount}.");
            }

            return explicitCount;
        }

        return Math.Max(ConcurrencyConfiguration.MinimumWorkerCount, SizedCoreCount(config) - 1);
    }

    internal static int ResolvePoolCap(ConcurrencyConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var workerCount = Resolve(config);
        var cpus = SizedCoreCount(config);
        var cap = config.MaximumPoolSize ?? cpus;
        cap = Math.Clamp(cap, workerCount, ConcurrencyConfiguration.MaximumWorkerCount);
        return Math.Max(1, cap);
    }

    internal static int LogicalProcessorCount() => Platform.Linux.ProcessorTopology.LogicalProcessorCount();

    internal static int PhysicalCoreCount() => Platform.Linux.ProcessorTopology.PhysicalCoreCount();

    private static int SizedCoreCount(ConcurrencyConfiguration config) =>
        config.AllowOversubscribe || config.Workload == WorkloadKind.IoBound
            ? LogicalProcessorCount()
            : PhysicalCoreCount();
}
