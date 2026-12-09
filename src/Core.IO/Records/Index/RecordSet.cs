// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.IO.Mapped;
using Core.IO.Records.Scan;

namespace Core.IO.Records.Index;

public sealed class RecordSet
{
    private readonly MappedFile _file;
    private readonly long[] _offsets;

    private RecordSet(MappedFile file, byte delimiter, long[] offsets, long count)
    {
        _file = file;
        _offsets = offsets;
        Delimiter = delimiter;
        Count = count;
    }

    public byte Delimiter { get; }

    public long Count { get; }

    public static async ValueTask<RecordSet> OpenAsync(
        MappedFile file,
        byte delimiter,
        int threads,
        int windowSize = MappedFileScan.DefaultWindowSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var offsets = await MappedFileIndex
            .BuildAsync(file, delimiter, threads, windowSize, cancellationToken)
            .ConfigureAwait(false);

        var count = offsets.Length == 0
            ? (file.Length == 0 ? 0L : 1L)
            : (offsets[^1] == file.Length - 1 ? offsets.Length : offsets.Length + 1L);

        return new RecordSet(file, delimiter, offsets, count);
    }

    public long Start(long index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        return index == 0 ? 0 : _offsets[(int)(index - 1)] + 1;
    }

    public long End(long index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        return index < _offsets.Length ? _offsets[(int)index] : _file.Length;
    }

    public ReadOnlySpan<byte> Record(long index)
    {
        var start = Start(index);
        var end = End(index);
        var length = end - start;

        return length <= int.MaxValue
            ? _file.Slice(start, (int)length)
            : throw new InvalidOperationException($"Record {index} is larger than {int.MaxValue} bytes.");
    }
}
