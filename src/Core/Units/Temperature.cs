// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Core.Results;

namespace Core.Units;

public readonly struct Temperature : IEquatable<Temperature>, IComparable<Temperature>
{
    private const long MillidegreesPerDegree = 1_000L;
    private const long KelvinOffsetInMillidegrees = 273_150L;

    private static readonly ulong[] HumanMultipliers = [1UL, (ulong)MillidegreesPerDegree];

    private static readonly string[] HumanSymbols = ["mC", "C"];

    private readonly long _millidegreesCelsius;

    public Temperature(long millidegreesCelsius)
    {
        _millidegreesCelsius = millidegreesCelsius;
    }

    public long MillidegreesCelsius => _millidegreesCelsius;

    public static Temperature FromMillidegreesCelsius(long millidegreesCelsius) => new(millidegreesCelsius);

    public static Temperature FromDegreesCelsius(long degreesCelsius) => new(checked(degreesCelsius * MillidegreesPerDegree));

    public static Temperature FromKelvin(long kelvin) => new(checked(kelvin * MillidegreesPerDegree - KelvinOffsetInMillidegrees));

    public static bool TryParse(ReadOnlySpan<char> text, out Temperature temperature)
    {
        temperature = default;
        if (!QuantityParser.TrySplit(text, out var number, out var suffix)
            || !TryGetUnit(suffix, out var multiplier, out var offset)
            || !QuantityParser.TryScale(number, multiplier, out var millidegrees))
        {
            return false;
        }

        if (offset != 0)
        {
            if (millidegrees < long.MinValue - offset)
            {
                return false;
            }

            millidegrees += offset;
        }

        temperature = new Temperature(millidegrees);
        return true;
    }

    public static Result<Temperature> Parse(ReadOnlySpan<char> text)
    {
        return TryParse(text, out var temperature)
            ? Result<Temperature>.Success(temperature)
            : Result<Temperature>.Failure(new CoreError("units.invalid", $"Invalid temperature: '{text.ToString()}'."));
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_millidegreesCelsius} mC");
    }

    public string ToHumanString()
    {
        return QuantityFormatter.ToHumanString(_millidegreesCelsius, HumanMultipliers, HumanSymbols);
    }

    public bool Equals(Temperature other)
    {
        return _millidegreesCelsius == other._millidegreesCelsius;
    }

    public override bool Equals(object? obj)
    {
        return obj is Temperature other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _millidegreesCelsius.GetHashCode();
    }

    public int CompareTo(Temperature other)
    {
        return _millidegreesCelsius.CompareTo(other._millidegreesCelsius);
    }

    public static Temperature operator +(Temperature left, Temperature right) => new(checked(left._millidegreesCelsius + right._millidegreesCelsius));

    public static Temperature operator -(Temperature left, Temperature right) => new(checked(left._millidegreesCelsius - right._millidegreesCelsius));

    public static Temperature operator -(Temperature value) => new(checked(-value._millidegreesCelsius));

    public static bool operator ==(Temperature left, Temperature right) => left.Equals(right);

    public static bool operator !=(Temperature left, Temperature right) => !left.Equals(right);

    public static bool operator <(Temperature left, Temperature right) => left._millidegreesCelsius < right._millidegreesCelsius;

    public static bool operator >(Temperature left, Temperature right) => left._millidegreesCelsius > right._millidegreesCelsius;

    public static bool operator <=(Temperature left, Temperature right) => left._millidegreesCelsius <= right._millidegreesCelsius;

    public static bool operator >=(Temperature left, Temperature right) => left._millidegreesCelsius >= right._millidegreesCelsius;

    private static bool TryGetUnit(ReadOnlySpan<char> suffix, out long multiplier, out long offset)
    {
        multiplier = 1;
        offset = 0;
        if (suffix.IsEmpty || suffix.SequenceEqual("mC") || suffix.SequenceEqual("m°C"))
        {
            return true;
        }

        if (suffix.SequenceEqual("C") || suffix.SequenceEqual("°C"))
        {
            multiplier = MillidegreesPerDegree;
            return true;
        }

        if (suffix.SequenceEqual("K"))
        {
            multiplier = MillidegreesPerDegree;
            offset = -KelvinOffsetInMillidegrees;
            return true;
        }

        return false;
    }
}
