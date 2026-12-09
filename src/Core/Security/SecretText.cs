// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Security;

public sealed class SecretText : IEquatable<SecretText>
{
    private readonly string _value;

    private SecretText(string value) => _value = value;

    public static SecretText Empty { get; } = new(string.Empty);

    public static SecretText From(string? value) => value is null ? Empty : new SecretText(value);

    public bool IsEmpty => _value.Length == 0;

    public string Reveal() => _value;

    public bool Equals(SecretText? other) =>
        other is not null && FixedTimeEquals(_value, other._value);

    public override bool Equals(object? obj) => Equals(obj as SecretText);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_value);

    public override string ToString() => IsEmpty ? "(none)" : "[redacted]";

    private static bool FixedTimeEquals(string left, string right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        var difference = 0;

        for (var index = 0; index < left.Length; index++)
        {
            difference |= left[index] ^ right[index];
        }

        return difference == 0;
    }
}
