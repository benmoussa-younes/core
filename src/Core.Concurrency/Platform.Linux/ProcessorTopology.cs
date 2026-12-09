// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Numerics;
using System.Runtime.InteropServices;

namespace Core.Concurrency.Platform.Linux;

internal static partial class ProcessorTopology
{
    private const string CpuRoot = "/sys/devices/system/cpu";

    private const string CgroupRoot = "/sys/fs/cgroup";

    internal const int MaximumCpuCount = 4096;

    private static readonly Lazy<int> PhysicalCores = new(
        () => CountPhysicalCores(CpuRoot, CountAllowedCpus(), AllowedCpuMask()),
        isThreadSafe: true);

    private static readonly Lazy<int> AllowedCpus = new(CountAllowedCpus, isThreadSafe: true);

    private static readonly Lazy<int> LogicalCpus = new(
        () => Math.Max(1, Math.Min(CountAllowedCpus(), QuotaProcessorCount() ?? int.MaxValue)),
        isThreadSafe: true);

    internal static int LogicalProcessorCount() => LogicalCpus.Value;

    internal static int PhysicalCoreCount() => PhysicalCores.Value;

    internal static int AllowedProcessorCount() => AllowedCpus.Value;

    internal static int CountPhysicalCores(string cpuRoot, int allowed) =>
        CountPhysicalCores(cpuRoot, allowed, affinity: null);

    internal static int CountPhysicalCores(string cpuRoot, int allowed, byte[]? affinity)
    {
        if (!File.Exists($"{cpuRoot}/cpu0/topology/core_id"))
        {
            return allowed;
        }

        var distinct = new HashSet<string>(StringComparer.Ordinal);

        var mask = affinity is not null && CountBits(affinity) > 0 ? affinity : null;

        for (var cpu = 0; cpu < MaximumCpuCount; cpu++)
        {
            if (mask is null)
            {
                if (cpu >= allowed)
                {
                    break;
                }
            }
            else if ((mask[cpu >> 3] & (1 << (cpu & 7))) == 0)
            {
                continue;
            }

            var path = $"{cpuRoot}/cpu{cpu}";

            if (!Directory.Exists(path))
            {
                if (mask is null)
                {
                    break;
                }

                continue;
            }

            distinct.Add(
                ReadTopology(path, "physical_package_id") + ":" + ReadTopology(path, "core_id"));
        }

        return distinct.Count > 0 ? distinct.Count : allowed;
    }

    private static byte[]? AllowedCpuMask()
    {
        var mask = new byte[MaximumCpuCount / 8];

        return sched_getaffinity(0, (nuint)mask.Length, mask) == 0 ? mask : null;
    }

    internal static byte[]? CurrentThreadMask()
    {
        var mask = new byte[MaximumCpuCount / 8];

        return sched_getaffinity(0, (nuint)mask.Length, mask) == 0 ? mask : null;
    }

    private static string ReadTopology(string cpuPath, string file)
    {
        try
        {
            return File.ReadAllText($"{cpuPath}/topology/{file}").Trim();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "?";
        }
    }

    private static int CountAllowedCpus()
    {
        var mask = new byte[MaximumCpuCount / 8];

        var result = sched_getaffinity(0, (nuint)mask.Length, mask);

        return result != 0
            ? FallbackProcessorCount()
            : CountBits(mask);
    }

    internal static int CountBits(byte[] mask)
    {
        var total = 0;
        foreach (var value in mask)
        {
            total += BitOperations.PopCount(value);
        }

        return Math.Max(total, 1);
    }

    internal static int FallbackProcessorCount() => Math.Max(Environment.ProcessorCount, 1);

    internal static int? QuotaProcessorCount() => QuotaProcessorCount(CgroupRoot);

    internal static int? QuotaProcessorCount(string cgroupRoot)
    {
        var v2 = ReadText(Path.Combine(cgroupRoot, "cpu.max"));
        if (v2 is not null)
        {
            var parts = v2.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2
                && !string.Equals(parts[0], "max", StringComparison.Ordinal)
                && long.TryParse(parts[0], out var v2Quota)
                && long.TryParse(parts[1], out var v2Period)
                && v2Quota > 0
                && v2Period > 0)
            {
                return CeilDivToInt(v2Quota, v2Period);
            }

            return null;
        }

        var quotaText = ReadText(Path.Combine(cgroupRoot, "cpu", "cpu.cfs_quota_us"));
        var periodText = ReadText(Path.Combine(cgroupRoot, "cpu", "cpu.cfs_period_us"));
        if (quotaText is not null
            && periodText is not null
            && long.TryParse(quotaText, out var quota)
            && long.TryParse(periodText, out var period)
            && quota > 0
            && period > 0)
        {
            return CeilDivToInt(quota, period);
        }

        return null;
    }

    private static int CeilDivToInt(long numerator, long denominator)
    {
        var value = (numerator + denominator - 1) / denominator;
        return value > int.MaxValue ? int.MaxValue : (int)Math.Max(value, 1);
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static bool PinCurrentThread(int ordinal)
    {
        var mask = CurrentThreadMask() ?? new byte[MaximumCpuCount / 8];
        return PinCurrentThread(ordinal, mask, Math.Max(CountBits(mask), 1));
    }

    internal static bool PinCurrentThread(int ordinal, byte[] mask, int allowed)
    {
        var target = ((ordinal % allowed) + allowed) % allowed;
        var pinned = new byte[mask.Length];
        var seen = 0;

        for (var cpu = 0; cpu < MaximumCpuCount; cpu++)
        {
            if ((mask[cpu >> 3] & (1 << (cpu & 7))) == 0)
            {
                continue;
            }

            if (seen++ == target)
            {
                pinned[cpu >> 3] = (byte)(1 << (cpu & 7));

                return sched_setaffinity(0, (nuint)pinned.Length, pinned) == 0;
            }
        }

        return false;
    }

    [LibraryImport("libc", EntryPoint = "sched_getaffinity", SetLastError = true)]
    private static partial int sched_getaffinity(int pid, nuint cpuSetSize, byte[] mask);

    [LibraryImport("libc", EntryPoint = "sched_setaffinity", SetLastError = true)]
    private static partial int sched_setaffinity(int pid, nuint cpuSetSize, byte[] mask);
}
