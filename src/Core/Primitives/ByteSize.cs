// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Core.Results;

namespace Core.Primitives;

public readonly struct ByteSize : IEquatable<ByteSize>, IComparable<ByteSize>
{
    private static readonly string[] Units = ["KiB", "MiB", "GiB", "TiB", "PiB"];

    private readonly long _bytes;

    public ByteSize(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        _bytes = bytes;
    }

    public long Bytes => _bytes;

    public static ByteSize FromBytes(long bytes) => new(bytes);

    public static ByteSize FromKibibytes(long kibibytes) => new(checked(kibibytes * 1024));

    public static ByteSize FromMebibytes(long mebibytes) => new(checked(mebibytes * 1024 * 1024));

    public static ByteSize FromGibibytes(long gibibytes) => new(checked(gibibytes * 1024 * 1024 * 1024));

    public static bool TryParse(ReadOnlySpan<char> text, out ByteSize size)
    {
        size = default;
        text = text.Trim();
        if (text.IsEmpty)
        {
            return false;
        }

        var index = 0;
        var dot = -1;

        while (index < text.Length && (char.IsAsciiDigit(text[index]) || text[index] == '.'))
        {
            if (text[index] == '.')
            {
                if (dot >= 0)
                {
                    return false;
                }

                dot = index;
            }

            index++;
        }

        if (index == 0)
        {
            return false;
        }

        var numberSpan = text[..index];
        if (numberSpan[^1] == '.')
        {
            return false;
        }

        if (!TryGetMultiplier(text[index..].TrimStart(), out var multiplier))
        {
            return false;
        }

        if (dot < 0)
        {
            if (!long.TryParse(numberSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var integer))
            {
                return false;
            }

            if (integer > long.MaxValue / multiplier)
            {
                return false;
            }

            size = new ByteSize(integer * multiplier);
            return true;
        }

        var fractionDigits = index - dot - 1;

        if (fractionDigits <= 18 &&
            numberSpan.Length <= 39 &&
            TryParseFractional(numberSpan, fractionDigits, multiplier, out var fastBytes))
        {
            size = new ByteSize(fastBytes);
            return true;
        }

        return TryParseFractionalDecimal(numberSpan, multiplier, out size);
    }

    private static bool TryParseFractional(ReadOnlySpan<char> numberSpan, int fractionDigits, long multiplier, out long bytes)
    {
        bytes = 0;
        var value = 0L;

        foreach (var character in numberSpan)
        {
            if (character == '.')
            {
                continue;
            }

            var digit = character - '0';

            if (value > (long.MaxValue - digit) / 10)
            {
                return TryParseFractionalWide(numberSpan, fractionDigits, multiplier, out bytes);
            }

            value = (value * 10) + digit;
        }

        var scale = Pow10(fractionDigits);
        var maxLongValue = long.MaxValue / multiplier;

        if (value <= maxLongValue)
        {
            var scaled = value * multiplier;

            if (scaled % scale != 0)
            {
                return false;
            }

            bytes = scaled / scale;
            return true;
        }

        var numerator = (Int128)value * multiplier;

        if (numerator % scale != 0)
        {
            return false;
        }

        var quotient = numerator / scale;

        if (quotient > long.MaxValue)
        {
            return false;
        }

        bytes = (long)quotient;
        return true;
    }

    private static bool TryParseFractionalWide(ReadOnlySpan<char> numberSpan, int fractionDigits, long multiplier, out long bytes)
    {
        bytes = 0;
        var value = Int128.Zero;

        foreach (var character in numberSpan)
        {
            if (character == '.')
            {
                continue;
            }

            value = (value * 10) + (character - '0');
        }

        var scale = Pow10(fractionDigits);
        var maximum = ((Int128)long.MaxValue * scale) / multiplier;

        if (value > maximum)
        {
            return false;
        }

        var numerator = value * multiplier;

        if (numerator % scale != 0)
        {
            return false;
        }

        bytes = (long)(numerator / scale);
        return true;
    }

    private static bool TryParseFractionalDecimal(ReadOnlySpan<char> numberSpan, long multiplier, out ByteSize size)
    {
        size = default;

        if (!decimal.TryParse(numberSpan, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        var bytes = number * multiplier;

        if (bytes != decimal.Truncate(bytes) || bytes > long.MaxValue)
        {
            return false;
        }

        size = new ByteSize((long)bytes);
        return true;
    }

    private static long Pow10(int digits)
    {
        var value = 1L;

        for (var index = 0; index < digits; index++)
        {
            value *= 10;
        }

        return value;
    }

    public static Result<ByteSize> Parse(ReadOnlySpan<char> text)
    {
        return TryParse(text, out var size)
            ? Result<ByteSize>.Success(size)
            : Result<ByteSize>.Failure(new CoreError("bytesize.invalid", $"Invalid byte size: '{text.ToString()}'."));
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_bytes} B");
    }

    public string ToHumanString()
    {
        if (_bytes < 1024)
        {
            Span<char> small = stackalloc char[24];
            var shortLength = WriteDecimal(_bytes, small);
            small[shortLength++] = ' ';
            small[shortLength++] = 'B';
            return new string(small[..shortLength]);
        }

        var divisor = 1024L;
        var unit = 0;
        while (unit < Units.Length - 1 && _bytes >= divisor * 1024)
        {
            divisor *= 1024;
            unit++;
        }

        var whole = _bytes / divisor;
        var tenths = (int)(((_bytes % divisor) * 10 + (divisor / 2)) / divisor);
        if (tenths >= 10)
        {
            tenths -= 10;
            whole++;
        }

        if (whole >= 1024 && unit < Units.Length - 1)
        {
            whole /= 1024;
            unit++;
        }

        Span<char> buffer = stackalloc char[32];
        var position = WriteDecimal(whole, buffer);

        if (tenths != 0)
        {
            buffer[position++] = '.';
            buffer[position++] = (char)('0' + tenths);
        }

        buffer[position++] = ' ';

        var unitText = Units[unit];

        for (var index = 0; index < unitText.Length; index++)
        {
            buffer[position + index] = unitText[index];
        }

        position += unitText.Length;

        return new string(buffer[..position]);
    }

    private static int WriteDecimal(long value, Span<char> buffer)
    {
        if (value < 10)
        {
            buffer[0] = (char)('0' + (int)value);
            return 1;
        }

        var digits = 1;
        var probe = value;

        while (probe >= 10)
        {
            probe /= 10;
            digits++;
        }

        var index = digits;

        while (index > 0)
        {
            buffer[--index] = (char)('0' + (int)(value % 10));
            value /= 10;
        }

        return digits;
    }

    public bool Equals(ByteSize other)
    {
        return _bytes == other._bytes;
    }

    public override bool Equals(object? obj)
    {
        return obj is ByteSize other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _bytes.GetHashCode();
    }

    public int CompareTo(ByteSize other)
    {
        return _bytes.CompareTo(other._bytes);
    }

    public static bool operator ==(ByteSize left, ByteSize right) => left.Equals(right);

    public static bool operator !=(ByteSize left, ByteSize right) => !left.Equals(right);

    public static bool operator <(ByteSize left, ByteSize right) => left._bytes < right._bytes;

    public static bool operator >(ByteSize left, ByteSize right) => left._bytes > right._bytes;

    public static bool operator <=(ByteSize left, ByteSize right) => left._bytes <= right._bytes;

    public static bool operator >=(ByteSize left, ByteSize right) => left._bytes >= right._bytes;

    private static bool TryGetMultiplier(ReadOnlySpan<char> suffix, out long multiplier)
    {
        multiplier = 1;

        if (suffix.IsEmpty || suffix.Equals("B", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (suffix.Equals("K", StringComparison.OrdinalIgnoreCase) || suffix.Equals("KiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024;
            return true;
        }

        if (suffix.Equals("M", StringComparison.OrdinalIgnoreCase) || suffix.Equals("MiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024 * 1024;
            return true;
        }

        if (suffix.Equals("G", StringComparison.OrdinalIgnoreCase) || suffix.Equals("GiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L * 1024 * 1024;
            return true;
        }

        if (suffix.Equals("T", StringComparison.OrdinalIgnoreCase) || suffix.Equals("TiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L * 1024 * 1024 * 1024;
            return true;
        }

        if (suffix.Equals("P", StringComparison.OrdinalIgnoreCase) || suffix.Equals("PiB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1024L * 1024 * 1024 * 1024 * 1024;
            return true;
        }

        if (suffix.Equals("KB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1000;
            return true;
        }

        if (suffix.Equals("MB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1000 * 1000;
            return true;
        }

        if (suffix.Equals("GB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1000L * 1000 * 1000;
            return true;
        }

        if (suffix.Equals("TB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1000L * 1000 * 1000 * 1000;
            return true;
        }

        if (suffix.Equals("PB", StringComparison.OrdinalIgnoreCase))
        {
            multiplier = 1000L * 1000 * 1000 * 1000 * 1000;
            return true;
        }

        return false;
    }
}
