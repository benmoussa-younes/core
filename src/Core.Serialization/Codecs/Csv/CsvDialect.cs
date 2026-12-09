// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Codecs.Csv;

public sealed class CsvDialect
{
    public CsvDialect(
        char delimiter = ',',
        char quote = '"',
        bool hasHeader = true,
        string lineEnding = "\n",
        bool writeBom = false)
    {
        if (delimiter is '\0' or '\r' or '\n' || delimiter > 0x7F)
        {
            throw new ArgumentException("The delimiter must be a single-byte character other than a newline.", nameof(delimiter));
        }

        if (quote > 0x7F || quote is '\r' or '\n')
        {
            throw new ArgumentException("The quote must be a single-byte character other than a newline, or '\\0'.", nameof(quote));
        }

        if (quote != '\0' && quote == delimiter)
        {
            throw new ArgumentException("The quote and the delimiter must differ.", nameof(quote));
        }

        if (lineEnding is not ("\n" or "\r\n" or "\r"))
        {
            throw new ArgumentException("The line ending must be '\\n', '\\r\\n' or '\\r'.", nameof(lineEnding));
        }

        Delimiter = delimiter;
        Quote = quote;
        HasHeader = hasHeader;
        LineEnding = lineEnding;
        WriteBom = writeBom;
    }

    public static CsvDialect Default { get; } = new();

    public char Delimiter { get; }

    public char Quote { get; }

    public bool HasHeader { get; }

    public string LineEnding { get; }

    public bool WriteBom { get; }

    internal bool HasQuote => Quote != '\0';
}
