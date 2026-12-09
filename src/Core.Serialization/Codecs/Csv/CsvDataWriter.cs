// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers;
using System.Globalization;
using Core.Results;
using Core.Serialization.Documents;
using Core.Serialization.Values;

namespace Core.Serialization.Codecs.Csv;

public static class CsvDataWriter
{
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    public static Result<bool> Write(DataDocument document, IBufferWriter<byte> writer) =>
        Write(document, writer, CsvDialect.Default);

    public static Result<bool> Write(DataDocument document, IBufferWriter<byte> writer, CsvDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(dialect);

        if (document.Sections.Count > 0)
        {
            return Result<bool>.Failure(
                new CoreError("serialization.invalid_document", "CSV holds a single table; a document with sections cannot be written."));
        }

        var table = document.Root;

        for (var column = 0; column < table.ColumnCount; column++)
        {
            if (table.Column(column).Kind == DataKind.Node)
            {
                return Result<bool>.Failure(
                    new CoreError("serialization.invalid_document", "CSV cannot hold a column of nested values."));
            }
        }

        if (table.ColumnCount == 0)
        {
            return Result<bool>.Success(true);
        }

        if (dialect.WriteBom)
        {
            var bom = writer.GetSpan(Bom.Length);
            Bom.CopyTo(bom);
            writer.Advance(Bom.Length);
        }

        var delimiter = (byte)dialect.Delimiter;

        if (dialect.HasHeader)
        {
            for (var column = 0; column < table.ColumnCount; column++)
            {
                if (column > 0)
                {
                    Utf8Buffer.WriteByte(writer, delimiter);
                }

                WriteField(writer, table.Schema[column].Name, dialect);
            }

            Utf8Buffer.Write(writer, dialect.LineEnding);
        }

        for (var row = 0; row < table.RowCount; row++)
        {
            for (var column = 0; column < table.ColumnCount; column++)
            {
                if (column > 0)
                {
                    Utf8Buffer.WriteByte(writer, delimiter);
                }

                var value = table[row, column];

                if (value.IsNull)
                {
                    WriteField(writer, string.Empty, dialect);
                }
                else if (value.Kind is DataKind.Date or DataKind.Time or DataKind.Timestamp)
                {
                    WriteField(writer, ToCsvTemporal(value), dialect);
                }
                else
                {
                    WriteField(writer, value.ToInvariantText(), dialect);
                }
            }

            Utf8Buffer.Write(writer, dialect.LineEnding);
        }

        return Result<bool>.Success(true);
    }

    public static Result<byte[]> WriteToUtf8Bytes(DataDocument document) =>
        WriteToUtf8Bytes(document, CsvDialect.Default);

    public static Result<byte[]> WriteToUtf8Bytes(DataDocument document, CsvDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(dialect);

        return Utf8Buffer.ToUtf8Bytes((document, dialect), static (state, writer) => Write(state.document, writer, state.dialect));
    }

    private static string ToCsvTemporal(DataValue value)
    {
        if (value.Kind == DataKind.Date)
        {
            _ = value.TryGetDate(out var date);
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (value.Kind == DataKind.Time)
        {
            _ = value.TryGetTime(out var time);
            return Fractional(time.ToString("HH:mm:ss", CultureInfo.InvariantCulture), time.Ticks);
        }

        _ = value.TryGetTimestamp(out var timestamp);
        return Fractional(timestamp.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture), timestamp.Ticks);
    }

    private static string Fractional(string wholeSeconds, long ticks)
    {
        var fraction = ticks % TimeSpan.TicksPerSecond;

        return fraction == 0
            ? wholeSeconds
            : string.Concat(wholeSeconds, ".", fraction.ToString("D7", CultureInfo.InvariantCulture).TrimEnd('0'));
    }

    private static void WriteField(IBufferWriter<byte> writer, string text, CsvDialect dialect)
    {
        if (!dialect.HasQuote || !NeedsQuoting(text, dialect))
        {
            Utf8Buffer.Write(writer, text);
            return;
        }

        var quote = (byte)dialect.Quote;
        Utf8Buffer.WriteByte(writer, quote);
        Utf8Buffer.Write(writer, text.Replace(new string(dialect.Quote, 1), new string(dialect.Quote, 2), StringComparison.Ordinal));
        Utf8Buffer.WriteByte(writer, quote);
    }

    private static bool NeedsQuoting(string text, CsvDialect dialect)
    {
        foreach (var character in text)
        {
            if (character == dialect.Delimiter || character == dialect.Quote || character == '\n' || character == '\r')
            {
                return true;
            }
        }

        return false;
    }
}
