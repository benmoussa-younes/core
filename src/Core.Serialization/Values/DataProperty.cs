// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Values;

public readonly struct DataProperty : IEquatable<DataProperty>
{
    public DataProperty(string name, DataNode value)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        Name = name;
        Value = value;
    }

    public string Name { get; }

    public DataNode Value { get; }

    public bool Equals(DataProperty other) =>
        string.Equals(Name, other.Name, StringComparison.Ordinal) && ReferenceEquals(Value, other.Value);

    public override bool Equals(object? obj) => obj is DataProperty other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Name, Value);

    public static bool operator ==(DataProperty left, DataProperty right) => left.Equals(right);

    public static bool operator !=(DataProperty left, DataProperty right) => !left.Equals(right);

    public override string ToString() => $"{Name}: {Value}";
}
