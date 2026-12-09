// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Core.Results;

namespace Core.Units;

public readonly struct Frequency : IEquatable<Frequency>, IComparable<Frequency>
{
    private const long HertzPerKilohertz = 1_000L;
    private const long HertzPerMegahertz = 1_000_000L;
    private const long HertzPerGigahertz = 1_000_000_000L;
    private const long HertzPerTerahertz = 1_000_000_000_000L;
    private const long HertzPerPetahertz = 1_000_000_000_000_000L;
    private const long HertzPerExahertz = 1_000_000_000_000_000_000L;

    private static readonly ulong[] HumanMultipliers =
    [
        1UL,
        (ulong)HertzPerKilohertz,
        (ulong)HertzPerMegahertz,
        (ulong)HertzPerGigahertz,
        (ulong)HertzPerTerahertz,
        (ulong)HertzPerPetahertz,
        (ulong)HertzPerExahertz,
    ];

    private static readonly string[] HumanSymbols = ["Hz", "kHz", "MHz", "GHz", "THz", "PHz", "EHz"];

    private readonly long _hertz;

    public Frequency(long hertz)
    {
        _hertz = hertz;
    }

    public long Hertz => _hertz;

    public static Frequency FromHertz(long hertz) => new(hertz);

    public static Frequency FromKilohertz(long kilohertz) => new(checked(kilohertz * HertzPerKilohertz));

    public static Frequency FromMegahertz(long megahertz) => new(checked(megahertz * HertzPerMegahertz));

    public static Frequency FromGigahertz(long gigahertz) => new(checked(gigahertz * HertzPerGigahertz));

    public static Frequency FromTerahertz(long terahertz) => new(checked(terahertz * HertzPerTerahertz));

    public static Frequency FromPetahertz(long petahertz) => new(checked(petahertz * HertzPerPetahertz));

    public static Frequency FromExahertz(long exahertz) => new(checked(exahertz * HertzPerExahertz));

    public static bool TryParse(ReadOnlySpan<char> text, out Frequency frequency)
    {
        frequency = default;
        if (!QuantityParser.TrySplit(text, out var number, out var suffix)
            || !TryGetMultiplier(suffix, out var multiplier)
            || !QuantityParser.TryScale(number, multiplier, out var hertz))
        {
            return false;
        }

        frequency = new Frequency(hertz);
        return true;
    }

    public static Result<Frequency> Parse(ReadOnlySpan<char> text)
    {
        return TryParse(text, out var frequency)
            ? Result<Frequency>.Success(frequency)
            : Result<Frequency>.Failure(new CoreError("units.invalid", $"Invalid frequency: '{text.ToString()}'."));
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_hertz} Hz");
    }

    public string ToHumanString()
    {
        return QuantityFormatter.ToHumanString(_hertz, HumanMultipliers, HumanSymbols);
    }

    public bool Equals(Frequency other)
    {
        return _hertz == other._hertz;
    }

    public override bool Equals(object? obj)
    {
        return obj is Frequency other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _hertz.GetHashCode();
    }

    public int CompareTo(Frequency other)
    {
        return _hertz.CompareTo(other._hertz);
    }

    public static Frequency operator +(Frequency left, Frequency right) => new(checked(left._hertz + right._hertz));

    public static Frequency operator -(Frequency left, Frequency right) => new(checked(left._hertz - right._hertz));

    public static Frequency operator -(Frequency value) => new(checked(-value._hertz));

    public static bool operator ==(Frequency left, Frequency right) => left.Equals(right);

    public static bool operator !=(Frequency left, Frequency right) => !left.Equals(right);

    public static bool operator <(Frequency left, Frequency right) => left._hertz < right._hertz;

    public static bool operator >(Frequency left, Frequency right) => left._hertz > right._hertz;

    public static bool operator <=(Frequency left, Frequency right) => left._hertz <= right._hertz;

    public static bool operator >=(Frequency left, Frequency right) => left._hertz >= right._hertz;

    private static bool TryGetMultiplier(ReadOnlySpan<char> suffix, out long multiplier)
    {
        multiplier = 1;
        if (suffix.IsEmpty || suffix.SequenceEqual("Hz"))
        {
            return true;
        }

        if (suffix.SequenceEqual("kHz"))
        {
            multiplier = HertzPerKilohertz;
            return true;
        }

        if (suffix.SequenceEqual("MHz"))
        {
            multiplier = HertzPerMegahertz;
            return true;
        }

        if (suffix.SequenceEqual("GHz"))
        {
            multiplier = HertzPerGigahertz;
            return true;
        }

        if (suffix.SequenceEqual("THz"))
        {
            multiplier = HertzPerTerahertz;
            return true;
        }

        if (suffix.SequenceEqual("PHz"))
        {
            multiplier = HertzPerPetahertz;
            return true;
        }

        if (suffix.SequenceEqual("EHz"))
        {
            multiplier = HertzPerExahertz;
            return true;
        }

        return false;
    }
}
