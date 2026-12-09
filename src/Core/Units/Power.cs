// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Core.Results;

namespace Core.Units;

public readonly struct Power : IEquatable<Power>, IComparable<Power>
{
    private const long MicrowattsPerMilliwatt = 1_000L;
    private const long MicrowattsPerWatt = 1_000_000L;
    private const long MicrowattsPerKilowatt = 1_000_000_000L;
    private const long MicrowattsPerMegawatt = 1_000_000_000_000L;
    private const long MicrowattsPerGigawatt = 1_000_000_000_000_000L;
    private const long MicrowattsPerTerawatt = 1_000_000_000_000_000_000L;

    private static readonly ulong[] HumanMultipliers =
    [
        1UL,
        (ulong)MicrowattsPerMilliwatt,
        (ulong)MicrowattsPerWatt,
        (ulong)MicrowattsPerKilowatt,
        (ulong)MicrowattsPerMegawatt,
        (ulong)MicrowattsPerGigawatt,
        (ulong)MicrowattsPerTerawatt,
    ];

    private static readonly string[] HumanSymbols = ["uW", "mW", "W", "kW", "MW", "GW", "TW"];

    private readonly long _microwatts;

    public Power(long microwatts)
    {
        _microwatts = microwatts;
    }

    public long Microwatts => _microwatts;

    public static Power FromMicrowatts(long microwatts) => new(microwatts);

    public static Power FromMilliwatts(long milliwatts) => new(checked(milliwatts * MicrowattsPerMilliwatt));

    public static Power FromWatts(long watts) => new(checked(watts * MicrowattsPerWatt));

    public static Power FromKilowatts(long kilowatts) => new(checked(kilowatts * MicrowattsPerKilowatt));

    public static Power FromMegawatts(long megawatts) => new(checked(megawatts * MicrowattsPerMegawatt));

    public static Power FromGigawatts(long gigawatts) => new(checked(gigawatts * MicrowattsPerGigawatt));

    public static Power FromTerawatts(long terawatts) => new(checked(terawatts * MicrowattsPerTerawatt));

    public static bool TryParse(ReadOnlySpan<char> text, out Power power)
    {
        power = default;
        if (!QuantityParser.TrySplit(text, out var number, out var suffix)
            || !TryGetMultiplier(suffix, out var multiplier)
            || !QuantityParser.TryScale(number, multiplier, out var microwatts))
        {
            return false;
        }

        power = new Power(microwatts);
        return true;
    }

    public static Result<Power> Parse(ReadOnlySpan<char> text)
    {
        return TryParse(text, out var power)
            ? Result<Power>.Success(power)
            : Result<Power>.Failure(new CoreError("units.invalid", $"Invalid power: '{text.ToString()}'."));
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_microwatts} uW");
    }

    public string ToHumanString()
    {
        return QuantityFormatter.ToHumanString(_microwatts, HumanMultipliers, HumanSymbols);
    }

    public bool Equals(Power other)
    {
        return _microwatts == other._microwatts;
    }

    public override bool Equals(object? obj)
    {
        return obj is Power other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _microwatts.GetHashCode();
    }

    public int CompareTo(Power other)
    {
        return _microwatts.CompareTo(other._microwatts);
    }

    public static Power operator +(Power left, Power right) => new(checked(left._microwatts + right._microwatts));

    public static Power operator -(Power left, Power right) => new(checked(left._microwatts - right._microwatts));

    public static Power operator -(Power value) => new(checked(-value._microwatts));

    public static bool operator ==(Power left, Power right) => left.Equals(right);

    public static bool operator !=(Power left, Power right) => !left.Equals(right);

    public static bool operator <(Power left, Power right) => left._microwatts < right._microwatts;

    public static bool operator >(Power left, Power right) => left._microwatts > right._microwatts;

    public static bool operator <=(Power left, Power right) => left._microwatts <= right._microwatts;

    public static bool operator >=(Power left, Power right) => left._microwatts >= right._microwatts;

    private static bool TryGetMultiplier(ReadOnlySpan<char> suffix, out long multiplier)
    {
        multiplier = 1;
        if (suffix.IsEmpty
            || suffix.SequenceEqual("uW")
            || suffix.SequenceEqual("µW")
            || suffix.SequenceEqual("μW"))
        {
            return true;
        }

        if (suffix.SequenceEqual("mW"))
        {
            multiplier = MicrowattsPerMilliwatt;
            return true;
        }

        if (suffix.SequenceEqual("W"))
        {
            multiplier = MicrowattsPerWatt;
            return true;
        }

        if (suffix.SequenceEqual("kW"))
        {
            multiplier = MicrowattsPerKilowatt;
            return true;
        }

        if (suffix.SequenceEqual("MW"))
        {
            multiplier = MicrowattsPerMegawatt;
            return true;
        }

        if (suffix.SequenceEqual("GW"))
        {
            multiplier = MicrowattsPerGigawatt;
            return true;
        }

        if (suffix.SequenceEqual("TW"))
        {
            multiplier = MicrowattsPerTerawatt;
            return true;
        }

        return false;
    }
}
