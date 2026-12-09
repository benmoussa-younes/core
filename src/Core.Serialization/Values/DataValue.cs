// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;

namespace Core.Serialization.Values;

public readonly struct DataValue : IEquatable<DataValue>
{
    private const long TimestampTicksMask = 0x3FFF_FFFF_FFFF_FFFFL;

    private readonly long _bits;
    private readonly object? _reference;
    private readonly DataKind _kind;

    private DataValue(DataKind kind, long bits, object? reference)
    {
        _kind = kind;
        _bits = bits;
        _reference = reference;
    }

    public static DataValue Null => default;

    public DataKind Kind => _kind;

    public bool IsNull => _kind == DataKind.Null;

    public static DataValue From(bool value) => new(DataKind.Boolean, value ? 1L : 0L, null);

    public static DataValue From(long value) => new(DataKind.Integer, value, null);

    public static DataValue From(double value) => new(DataKind.Number, BitConverter.DoubleToInt64Bits(value), null);

    public static DataValue From(decimal value) => new(DataKind.Decimal, 0L, value);

    public static DataValue From(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new DataValue(DataKind.Text, 0L, value);
    }

    public static DataValue From(DateOnly value) => new(DataKind.Date, value.DayNumber, null);

    public static DataValue From(TimeOnly value) => new(DataKind.Time, value.Ticks, null);

    public static DataValue From(DateTime value) =>
        new(DataKind.Timestamp, (long)((ulong)(uint)value.Kind << 62) | value.Ticks, null);

    public static DataValue FromNode(DataNode value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new DataValue(DataKind.Node, 0L, value);
    }

    public bool TryGetBoolean(out bool value)
    {
        value = _bits != 0;
        return _kind == DataKind.Boolean;
    }

    public bool TryGetInteger(out long value)
    {
        value = _bits;
        return _kind == DataKind.Integer;
    }

    public bool TryGetNumber(out double value)
    {
        switch (_kind)
        {
            case DataKind.Number:
                value = BitConverter.Int64BitsToDouble(_bits);
                return true;
            case DataKind.Integer:
                value = _bits;
                return true;
            default:
                value = 0d;
                return false;
        }
    }

    public bool TryGetDecimal(out decimal value)
    {
        switch (_kind)
        {
            case DataKind.Decimal:
                value = (decimal)_reference!;
                return true;
            case DataKind.Integer:
                value = _bits;
                return true;
            default:
                value = 0m;
                return false;
        }
    }

    public bool TryGetText(out string? value)
    {
        value = _reference as string;
        return _kind == DataKind.Text;
    }

    public bool TryGetDate(out DateOnly value)
    {
        if (_kind == DataKind.Date)
        {
            value = DateOnly.FromDayNumber((int)_bits);
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetTime(out TimeOnly value)
    {
        if (_kind == DataKind.Time)
        {
            value = new TimeOnly(_bits);
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetTimestamp(out DateTime value)
    {
        if (_kind == DataKind.Timestamp)
        {
            value = new DateTime(_bits & TimestampTicksMask, (DateTimeKind)((ulong)_bits >> 62));
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetNode(out DataNode? value)
    {
        value = _reference as DataNode;
        return _kind == DataKind.Node;
    }

    public string ToInvariantText()
    {
        string text = string.Empty;

        switch (_kind)
        {
            case DataKind.Boolean:
                text = _bits != 0 ? "true" : "false";
                break;
            case DataKind.Integer:
                text = _bits.ToString(CultureInfo.InvariantCulture);
                break;
            case DataKind.Number:
                text = BitConverter.Int64BitsToDouble(_bits).ToString("R", CultureInfo.InvariantCulture);
                break;
            case DataKind.Decimal:
                text = ((decimal)_reference!).ToString(CultureInfo.InvariantCulture);
                break;
            case DataKind.Text:
                text = _reference as string ?? string.Empty;
                break;
            case DataKind.Date:
                text = DateOnly.FromDayNumber((int)_bits).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                break;
            case DataKind.Time:
                text = new TimeOnly(_bits).ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
                break;
            case DataKind.Timestamp:
                text = new DateTime(_bits & TimestampTicksMask, (DateTimeKind)((ulong)_bits >> 62))
                    .ToString("O", CultureInfo.InvariantCulture);
                break;
            case DataKind.Node:
                throw new InvalidOperationException("A nested node has no single invariant text form.");
        }

        return text;
    }

    public bool Equals(DataValue other)
    {
        bool equals = false;

        switch (_kind)
        {
            case DataKind.Null:
                equals = other._kind == DataKind.Null;
                break;
            case DataKind.Boolean:
            case DataKind.Integer:
            case DataKind.Date:
            case DataKind.Time:
            case DataKind.Timestamp:
                equals = other._kind == _kind && _bits == other._bits;
                break;
            case DataKind.Number:
                equals = other._kind == DataKind.Number && _bits == other._bits;
                break;
            case DataKind.Decimal:
                equals = other._kind == DataKind.Decimal && (decimal)_reference! == (decimal)other._reference!;
                break;
            case DataKind.Text:
                equals = other._kind == DataKind.Text && string.Equals(_reference as string, other._reference as string, StringComparison.Ordinal);
                break;
            case DataKind.Node:
                equals = other._kind == DataKind.Node && ReferenceEquals(_reference, other._reference);
                break;
        }

        return equals;
    }

    public override bool Equals(object? obj) => obj is DataValue other && Equals(other);

    public override int GetHashCode()
    {
        int hash = 0;

        switch (_kind)
        {
            case DataKind.Null:
                hash = 0;
                break;
            case DataKind.Boolean:
            case DataKind.Integer:
            case DataKind.Number:
            case DataKind.Date:
            case DataKind.Time:
            case DataKind.Timestamp:
                hash = HashCode.Combine(_kind, _bits);
                break;
            case DataKind.Decimal:
                hash = HashCode.Combine(_kind, (decimal)_reference!);
                break;
            case DataKind.Text:
                hash = HashCode.Combine(_kind, _reference as string);
                break;
            case DataKind.Node:
                hash = HashCode.Combine(_kind, _reference);
                break;
        }

        return hash;
    }

    public static bool operator ==(DataValue left, DataValue right) => left.Equals(right);

    public static bool operator !=(DataValue left, DataValue right) => !left.Equals(right);

    public override string ToString() => _kind == DataKind.Node ? "Node" : ToInvariantText();
}
