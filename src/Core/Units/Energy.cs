// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Core.Results;

namespace Core.Units;

public readonly struct Energy : IEquatable<Energy>, IComparable<Energy>
{
    private const long MicrojoulesPerMillijoule = 1_000L;
    private const long MicrojoulesPerJoule = 1_000_000L;
    private const long MicrojoulesPerKilojoule = 1_000_000_000L;
    private const long MicrojoulesPerMegajoule = 1_000_000_000_000L;
    private const long MicrojoulesPerGigajoule = 1_000_000_000_000_000L;
    private const long MicrojoulesPerTerajoule = 1_000_000_000_000_000_000L;

    private static readonly ulong[] HumanMultipliers =
    [
        1UL,
        (ulong)MicrojoulesPerMillijoule,
        (ulong)MicrojoulesPerJoule,
        (ulong)MicrojoulesPerKilojoule,
        (ulong)MicrojoulesPerMegajoule,
        (ulong)MicrojoulesPerGigajoule,
        (ulong)MicrojoulesPerTerajoule,
    ];

    private static readonly string[] HumanSymbols = ["uJ", "mJ", "J", "kJ", "MJ", "GJ", "TJ"];

    private readonly long _microjoules;

    public Energy(long microjoules)
    {
        _microjoules = microjoules;
    }

    public long Microjoules => _microjoules;

    public static Energy FromMicrojoules(long microjoules) => new(microjoules);

    public static Energy FromMillijoules(long millijoules) => new(checked(millijoules * MicrojoulesPerMillijoule));

    public static Energy FromJoules(long joules) => new(checked(joules * MicrojoulesPerJoule));

    public static Energy FromKilojoules(long kilojoules) => new(checked(kilojoules * MicrojoulesPerKilojoule));

    public static Energy FromMegajoules(long megajoules) => new(checked(megajoules * MicrojoulesPerMegajoule));

    public static Energy FromGigajoules(long gigajoules) => new(checked(gigajoules * MicrojoulesPerGigajoule));

    public static Energy FromTerajoules(long terajoules) => new(checked(terajoules * MicrojoulesPerTerajoule));

    public static bool TryParse(ReadOnlySpan<char> text, out Energy energy)
    {
        energy = default;
        if (!QuantityParser.TrySplit(text, out var number, out var suffix)
            || !TryGetMultiplier(suffix, out var multiplier)
            || !QuantityParser.TryScale(number, multiplier, out var microjoules))
        {
            return false;
        }

        energy = new Energy(microjoules);
        return true;
    }

    public static Result<Energy> Parse(ReadOnlySpan<char> text)
    {
        return TryParse(text, out var energy)
            ? Result<Energy>.Success(energy)
            : Result<Energy>.Failure(new CoreError("units.invalid", $"Invalid energy: '{text.ToString()}'."));
    }

    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture, $"{_microjoules} uJ");
    }

    public string ToHumanString()
    {
        return QuantityFormatter.ToHumanString(_microjoules, HumanMultipliers, HumanSymbols);
    }

    public bool Equals(Energy other)
    {
        return _microjoules == other._microjoules;
    }

    public override bool Equals(object? obj)
    {
        return obj is Energy other && Equals(other);
    }

    public override int GetHashCode()
    {
        return _microjoules.GetHashCode();
    }

    public int CompareTo(Energy other)
    {
        return _microjoules.CompareTo(other._microjoules);
    }

    public static Energy operator +(Energy left, Energy right) => new(checked(left._microjoules + right._microjoules));

    public static Energy operator -(Energy left, Energy right) => new(checked(left._microjoules - right._microjoules));

    public static Energy operator -(Energy value) => new(checked(-value._microjoules));

    public static bool operator ==(Energy left, Energy right) => left.Equals(right);

    public static bool operator !=(Energy left, Energy right) => !left.Equals(right);

    public static bool operator <(Energy left, Energy right) => left._microjoules < right._microjoules;

    public static bool operator >(Energy left, Energy right) => left._microjoules > right._microjoules;

    public static bool operator <=(Energy left, Energy right) => left._microjoules <= right._microjoules;

    public static bool operator >=(Energy left, Energy right) => left._microjoules >= right._microjoules;

    private static bool TryGetMultiplier(ReadOnlySpan<char> suffix, out long multiplier)
    {
        multiplier = 1;
        if (suffix.IsEmpty
            || suffix.SequenceEqual("uJ")
            || suffix.SequenceEqual("µJ")
            || suffix.SequenceEqual("μJ"))
        {
            return true;
        }

        if (suffix.SequenceEqual("mJ"))
        {
            multiplier = MicrojoulesPerMillijoule;
            return true;
        }

        if (suffix.SequenceEqual("J"))
        {
            multiplier = MicrojoulesPerJoule;
            return true;
        }

        if (suffix.SequenceEqual("kJ"))
        {
            multiplier = MicrojoulesPerKilojoule;
            return true;
        }

        if (suffix.SequenceEqual("MJ"))
        {
            multiplier = MicrojoulesPerMegajoule;
            return true;
        }

        if (suffix.SequenceEqual("GJ"))
        {
            multiplier = MicrojoulesPerGigajoule;
            return true;
        }

        if (suffix.SequenceEqual("TJ"))
        {
            multiplier = MicrojoulesPerTerajoule;
            return true;
        }

        return false;
    }
}
