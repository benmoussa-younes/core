// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.IO.Mapped;
using Core.IO.Pipeline;

namespace Core.IO.Records.Scan;

public static class MappedFileScan
{
    public const int DefaultWindowSize = 1 << 20;

    public static long CountSequential(MappedFile file, byte value, int windowSize = DefaultWindowSize)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        using var lease = file.Lease();

        var count = 0L;

        foreach (var window in Windows(file.Length, windowSize))
        {
            count += CountInWindow(file, value, window);
        }

        return count;
    }

    public static async ValueTask<long> CountAsync(
        MappedFile file,
        byte value,
        int threads,
        int windowSize = DefaultWindowSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        ValidateThreads(threads);

        await Task.CompletedTask.ConfigureAwait(false);

        using var lease = file.Lease();
        return CountParallel(file, value, threads, windowSize, cancellationToken);
    }

    private static long CountParallel(
        MappedFile file,
        byte value,
        int threads,
        int windowSize,
        CancellationToken cancellationToken)
    {
        var windows = CountWindows(file.Length, windowSize);

        if (windows == 0)
        {
            return 0;
        }

        var counts = new long[windows];

        Parallel.For(
            0,
            windows,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = threads,
                CancellationToken = cancellationToken,
            },
            index =>
            {
                var offset = (long)index * windowSize;
                var length = (int)Math.Min(windowSize, file.Length - offset);
                counts[index] = file.Slice(offset, length).Count(value);
            });

        var total = 0L;

        for (var index = 0; index < counts.Length; index++)
        {
            total += counts[index];
        }

        return total;
    }

    private static long CountInWindow(MappedFile file, byte value, Window window)
    {
        return file.Slice(window.Offset, window.Length).Count(value);
    }

    private static int CountWindows(long length, int windowSize) =>
        length == 0 ? 0 : (int)(((length - 1) / windowSize) + 1);

    private static void ValidateThreads(int threads)
    {
        if (threads is < 1 or > BlockPipelineOptions.MaximumThreads)
        {
            throw new ArgumentOutOfRangeException(
                nameof(threads),
                threads,
                $"The thread count must be between 1 and {BlockPipelineOptions.MaximumThreads}.");
        }
    }

    private static IEnumerable<Window> Windows(long length, int windowSize)
    {
        for (long offset = 0; offset < length; offset += windowSize)
        {
            yield return new Window(offset, (int)Math.Min(windowSize, length - offset));
        }
    }

    private readonly record struct Window(long Offset, int Length);
}
