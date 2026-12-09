// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Tables;

public readonly struct DataField : IEquatable<DataField>
{
    public DataField(string name, Values.DataKind kind)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (kind == Values.DataKind.Null)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "A field must have a concrete kind.");
        }

        Name = name;
        Kind = kind;
    }

    public string Name { get; }

    public Values.DataKind Kind { get; }

    public bool Equals(DataField other) =>
        Kind == other.Kind && string.Equals(Name, other.Name, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DataField other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Name, Kind);

    public static bool operator ==(DataField left, DataField right) => left.Equals(right);

    public static bool operator !=(DataField left, DataField right) => !left.Equals(right);

    public override string ToString() => $"{Name}:{Kind}";
}
