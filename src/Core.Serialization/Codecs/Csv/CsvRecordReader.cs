// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Text;

namespace Core.Serialization.Codecs.Csv;

internal sealed class CsvRecordReader
{
    private readonly List<CsvField> _fields = [];
    private readonly byte _delimiter;
    private readonly byte _quote;
    private readonly bool _hasQuote;
    private int _position;
    private bool _terminated;

    internal CsvRecordReader(CsvDialect dialect)
    {
        _delimiter = (byte)dialect.Delimiter;
        _hasQuote = dialect.HasQuote;
        _quote = _hasQuote ? (byte)dialect.Quote : (byte)0;
    }

    internal readonly record struct CsvField(int Start, int Length, bool Quoted);

    internal bool TryRead(ReadOnlySpan<byte> data, out ReadOnlySpan<CsvField> fields)
    {
        _fields.Clear();

        if (_position >= data.Length)
        {
            fields = default;
            return false;
        }

        while (true)
        {
            _fields.Add(ReadField(data));

            if (_position >= data.Length)
            {
                break;
            }

            if (data[_position] == _delimiter)
            {
                _position++;

                if (_position >= data.Length)
                {
                    _fields.Add(new CsvField(_position, 0, false));
                    break;
                }

                continue;
            }

            var terminator = data[_position];
            _position++;

            if (terminator == (byte)'\r' && _position < data.Length && data[_position] == (byte)'\n')
            {
                _position++;
            }

            _terminated = true;
            break;
        }

        fields = CollectionsMarshal.AsSpan(_fields);
        return true;
    }

    internal bool TryReadRecord(
        ReadOnlySpan<byte> data,
        bool atEof,
        out ReadOnlySpan<CsvField> fields,
        out int consumed,
        out bool complete)
    {
        _position = 0;
        _terminated = false;

        var read = TryRead(data, out fields);
        consumed = _position;

        complete = read && (_terminated || atEof);

        if (complete && !atEof && consumed > 0 && data[consumed - 1] == (byte)'\r')
        {
            complete = false;
        }

        return read;
    }

    internal static string Decode(ReadOnlySpan<byte> data, CsvField field, byte quote)
    {
        var span = data.Slice(field.Start, field.Length);

        if (!field.Quoted)
        {
            return Encoding.UTF8.GetString(span);
        }

        if (span.Length >= 2 && span[0] == quote && span[^1] == quote)
        {
            span = span[1..^1];
        }
        else if (span.Length >= 1 && span[0] == quote)
        {
            span = span[1..];
        }

        return span.Contains(quote)
            ? Encoding.UTF8.GetString(span).Replace(new string((char)quote, 2), new string((char)quote, 1), StringComparison.Ordinal)
            : Encoding.UTF8.GetString(span);
    }

    private CsvField ReadField(ReadOnlySpan<byte> data)
    {
        if (_hasQuote && data[_position] == _quote)
        {
            var start = _position;
            _position++;

            while (_position < data.Length)
            {
                if (data[_position] == _quote)
                {
                    if (_position + 1 < data.Length && data[_position + 1] == _quote)
                    {
                        _position += 2;
                        continue;
                    }

                    _position++;
                    break;
                }

                _position++;
            }

            var end = _position;

            while (_position < data.Length &&
                data[_position] != _delimiter &&
                data[_position] != (byte)'\n' &&
                data[_position] != (byte)'\r')
            {
                _position++;
            }

            return new CsvField(start, end - start, true);
        }

        var fieldStart = _position;

        while (_position < data.Length &&
            data[_position] != _delimiter &&
            data[_position] != (byte)'\n' &&
            data[_position] != (byte)'\r')
        {
            _position++;
        }

        return new CsvField(fieldStart, _position - fieldStart, false);
    }
}
