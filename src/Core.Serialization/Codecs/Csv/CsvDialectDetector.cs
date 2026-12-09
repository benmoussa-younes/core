// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Codecs.Csv;

public static class CsvDialectDetector
{
    public const int MaximumSampleLength = 64 * 1024;

    private static readonly byte[] Candidates = [(byte)',', (byte)';', (byte)'\t', (byte)'|'];

    public static CsvDialect Detect(ReadOnlySpan<byte> utf8)
    {
        var sample = utf8.Length <= MaximumSampleLength ? utf8 : utf8[..MaximumSampleLength];

        var best = CsvDialect.Default;
        var bestScore = 0;
        var quote = (byte)CsvDialect.Default.Quote;

        foreach (var candidate in Candidates)
        {
            var score = Score(sample, candidate, quote);

            if (score > bestScore)
            {
                bestScore = score;
                best = new CsvDialect(delimiter: (char)candidate);
            }
        }

        return best;
    }

    private static int Score(ReadOnlySpan<byte> sample, byte delimiter, byte quote)
    {
        var counts = new Dictionary<int, int>();
        var records = 0;
        var start = 0;

        while (start <= sample.Length)
        {
            var newline = sample[start..].IndexOf((byte)'\n');
            var line = newline < 0 ? sample[start..] : sample.Slice(start, newline);
            start = newline < 0 ? sample.Length + 1 : start + newline + 1;

            if (!IsWhiteSpace(line))
            {
                line = TrimTrailingCarriageReturn(line);
            }

            if (IsWhiteSpace(line))
            {
                continue;
            }

            var fields = CountFields(line, delimiter, quote);
            counts[fields] = counts.TryGetValue(fields, out var seen) ? seen + 1 : 1;
            records++;
        }

        if (records == 0)
        {
            return 0;
        }

        var modal = 0;
        var modalCount = 0;

        foreach (var pair in counts)
        {
            if (pair.Value > modalCount || (pair.Value == modalCount && pair.Key > modal))
            {
                modal = pair.Key;
                modalCount = pair.Value;
            }
        }

        return modal <= 1 ? 0 : modalCount;
    }

    private static int CountFields(ReadOnlySpan<byte> line, byte delimiter, byte quote)
    {
        var fields = 1;
        var inQuotes = false;

        for (var index = 0; index < line.Length; index++)
        {
            var value = line[index];

            if (value == quote)
            {
                if (inQuotes && index + 1 < line.Length && line[index + 1] == quote)
                {
                    index++;
                    continue;
                }

                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && value == delimiter)
            {
                fields++;
            }
        }

        return fields;
    }

    private static bool IsWhiteSpace(ReadOnlySpan<byte> line)
    {
        foreach (var value in line)
        {
            if (value is not ((byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n' or (byte)'\v' or (byte)'\f'))
            {
                return false;
            }
        }

        return true;
    }

    private static ReadOnlySpan<byte> TrimTrailingCarriageReturn(ReadOnlySpan<byte> line)
    {
        while (!line.IsEmpty && line[^1] == (byte)'\r')
        {
            line = line[..^1];
        }

        return line;
    }
}
