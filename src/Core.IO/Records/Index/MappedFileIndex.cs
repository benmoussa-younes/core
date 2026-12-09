// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.IO.Mapped;
using Core.IO.Pipeline;
using Core.IO.Records.Scan;

namespace Core.IO.Records.Index;

public static class MappedFileIndex
{
    public const long MaxOffsets = 1L << 26;

    public static ValueTask<long[]> BuildAsync(
        MappedFile file,
        byte delimiter,
        int threads,
        int windowSize = MappedFileScan.DefaultWindowSize,
        CancellationToken cancellationToken = default) =>
        BuildAsync(file, delimiter, threads, MaxOffsets, windowSize, cancellationToken);

    internal static async ValueTask<long[]> BuildAsync(
        MappedFile file,
        byte delimiter,
        int threads,
        long maxOffsets,
        int windowSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        ValidateThreads(threads);

        await Task.CompletedTask.ConfigureAwait(false);

        return Build(file, delimiter, threads, maxOffsets, windowSize, cancellationToken);
    }

    private static long[] Build(
        MappedFile file,
        byte delimiter,
        int threads,
        long maxOffsets,
        int windowSize,
        CancellationToken cancellationToken)
    {
        var windows = CountWindows(file.Length, windowSize);
        var counts = new long[windows];

        if (windows > 0)
        {
            Parallel.For(
                0,
                windows,
                CreateOptions(threads, cancellationToken),
                index =>
                {
                    var window = WindowAt(file.Length, windowSize, index);
                    counts[index] = CountInWindow(file, delimiter, window);
                });
        }

        var bases = new long[windows];
        var total = 0L;

        for (var index = 0; index < windows; index++)
        {
            bases[index] = total;
            total += counts[index];
        }

        var offsets = total <= maxOffsets
            ? new long[total]
            : throw new InvalidOperationException($"An index of {total} offsets exceeds the maximum of {maxOffsets}.");

        if (windows > 0)
        {
            Parallel.For(
                0,
                windows,
                CreateOptions(threads, cancellationToken),
                index =>
                {
                    var window = WindowAt(file.Length, windowSize, index);
                    FillWindow(file, delimiter, window, bases[index], offsets);
                });
        }

        return offsets;
    }

    private static ParallelOptions CreateOptions(int threads, CancellationToken cancellationToken) =>
        new()
        {
            MaxDegreeOfParallelism = threads,
            CancellationToken = cancellationToken,
        };

    private static int CountWindows(long length, int windowSize)
    {
        return length == 0 ? 0 : (int)(((length - 1) / windowSize) + 1);
    }

    private static Window WindowAt(long length, int windowSize, int index)
    {
        var offset = (long)index * windowSize;
        return new Window(index, offset, (int)Math.Min(windowSize, length - offset));
    }

    private static long CountInWindow(MappedFile file, byte delimiter, Window window)
    {
        return file.Slice(window.Offset, window.Length).Count(delimiter);
    }

    private static int FillWindow(
        MappedFile file,
        byte delimiter,
        Window window,
        long baseOffset,
        long[] offsets)
    {
        var span = file.Slice(window.Offset, window.Length);
        var index = (int)baseOffset;
        var filled = 0;
        var position = 0;

        while (position < span.Length)
        {
            var found = span[position..].IndexOf(delimiter);

            if (found < 0)
            {
                break;
            }

            position += found;
            offsets[index++] = window.Offset + position;
            filled++;
            position++;
        }

        return filled;
    }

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

    private readonly record struct Window(int Index, long Offset, int Length);
}
