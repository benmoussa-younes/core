// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.InteropServices;
using Core.Serialization.Values;

namespace Core.Serialization.Tables;

public sealed class DataColumn
{
    private enum Storage
    {
        Text,
        Node,
        Boolean,
        Integer,
        Number,
        Decimal,
        Date,
        Time,
        Timestamp,
    }

    private readonly Storage _storage;
    private readonly List<string?>? _text;
    private readonly List<DataNode?>? _node;
    private readonly List<bool>? _boolean;
    private readonly List<bool>? _booleanNulls;
    private readonly List<long>? _integer;
    private readonly List<bool>? _integerNulls;
    private readonly List<double>? _number;
    private readonly List<bool>? _numberNulls;
    private readonly List<decimal>? _decimal;
    private readonly List<bool>? _decimalNulls;
    private readonly List<DateOnly>? _date;
    private readonly List<bool>? _dateNulls;
    private readonly List<TimeOnly>? _time;
    private readonly List<bool>? _timeNulls;
    private readonly List<DateTime>? _timestamp;
    private readonly List<bool>? _timestampNulls;

    internal DataColumn(string name, DataKind kind)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Kind = kind;
        _storage = Map(kind);

        switch (_storage)
        {
            case Storage.Text:
                _text = [];
                break;
            case Storage.Node:
                _node = [];
                break;
            case Storage.Boolean:
                _boolean = [];
                _booleanNulls = [];
                break;
            case Storage.Integer:
                _integer = [];
                _integerNulls = [];
                break;
            case Storage.Number:
                _number = [];
                _numberNulls = [];
                break;
            case Storage.Decimal:
                _decimal = [];
                _decimalNulls = [];
                break;
            case Storage.Date:
                _date = [];
                _dateNulls = [];
                break;
            case Storage.Time:
                _time = [];
                _timeNulls = [];
                break;
            case Storage.Timestamp:
                _timestamp = [];
                _timestampNulls = [];
                break;
        }
    }

    public string Name { get; private set; }

    public DataKind Kind { get; }

    public int Count
    {
        get
        {
            int count = 0;

            switch (_storage)
            {
                case Storage.Text:
                    count = _text!.Count;
                    break;
                case Storage.Node:
                    count = _node!.Count;
                    break;
                case Storage.Boolean:
                    count = _boolean!.Count;
                    break;
                case Storage.Integer:
                    count = _integer!.Count;
                    break;
                case Storage.Number:
                    count = _number!.Count;
                    break;
                case Storage.Decimal:
                    count = _decimal!.Count;
                    break;
                case Storage.Date:
                    count = _date!.Count;
                    break;
                case Storage.Time:
                    count = _time!.Count;
                    break;
                case Storage.Timestamp:
                    count = _timestamp!.Count;
                    break;
            }

            return count;
        }
    }

    internal static bool CanStore(DataKind kind, DataValue value)
    {
        if (value.IsNull)
        {
            return true;
        }

        bool canStore = false;

        switch (kind)
        {
            case DataKind.Null:
                canStore = false;
                break;
            case DataKind.Boolean:
                canStore = value.Kind == DataKind.Boolean;
                break;
            case DataKind.Integer:
                canStore = value.Kind == DataKind.Integer;
                break;
            case DataKind.Number:
                canStore = value.Kind is DataKind.Number or DataKind.Integer;
                break;
            case DataKind.Decimal:
                canStore = value.Kind is DataKind.Decimal or DataKind.Integer;
                break;
            case DataKind.Text:
                canStore = value.Kind == DataKind.Text;
                break;
            case DataKind.Node:
                canStore = value.Kind == DataKind.Node;
                break;
            case DataKind.Date:
                canStore = value.Kind == DataKind.Date;
                break;
            case DataKind.Time:
                canStore = value.Kind == DataKind.Time;
                break;
            case DataKind.Timestamp:
                canStore = value.Kind == DataKind.Timestamp;
                break;
        }

        return canStore;
    }

    public ReadOnlySpan<long> Integers => Typed(Storage.Integer, _integer);

    public ReadOnlySpan<double> Numbers => Typed(Storage.Number, _number);

    public ReadOnlySpan<bool> Booleans => Typed(Storage.Boolean, _boolean);

    public ReadOnlySpan<decimal> Decimals => Typed(Storage.Decimal, _decimal);

    public ReadOnlySpan<DateOnly> Dates => Typed(Storage.Date, _date);

    public ReadOnlySpan<TimeOnly> Times => Typed(Storage.Time, _time);

    public ReadOnlySpan<DateTime> Timestamps => Typed(Storage.Timestamp, _timestamp);

    public ReadOnlySpan<string?> Texts => Typed(Storage.Text, _text);

    private ReadOnlySpan<T> Typed<T>(Storage storage, List<T>? values) => _storage == storage
        ? CollectionsMarshal.AsSpan(values!)
        : throw new InvalidOperationException($"The column '{Name}' is {Kind}, not {storage}.");

    public DataValue Get(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        DataValue value = DataValue.Null;

        switch (_storage)
        {
            case Storage.Text:
                value = _text![index] is { } text ? DataValue.From(text) : DataValue.Null;
                break;
            case Storage.Node:
                value = _node![index] is { } node ? DataValue.FromNode(node) : DataValue.Null;
                break;
            case Storage.Boolean:
                value = _booleanNulls![index] ? DataValue.Null : DataValue.From(_boolean![index]);
                break;
            case Storage.Integer:
                value = _integerNulls![index] ? DataValue.Null : DataValue.From(_integer![index]);
                break;
            case Storage.Number:
                value = _numberNulls![index] ? DataValue.Null : DataValue.From(_number![index]);
                break;
            case Storage.Decimal:
                value = _decimalNulls![index] ? DataValue.Null : DataValue.From(_decimal![index]);
                break;
            case Storage.Date:
                value = _dateNulls![index] ? DataValue.Null : DataValue.From(_date![index]);
                break;
            case Storage.Time:
                value = _timeNulls![index] ? DataValue.Null : DataValue.From(_time![index]);
                break;
            case Storage.Timestamp:
                value = _timestampNulls![index] ? DataValue.Null : DataValue.From(_timestamp![index]);
                break;
        }

        return value;
    }

    internal bool HasNulls() => _storage switch
    {
        Storage.Boolean => _booleanNulls!.Contains(true),
        Storage.Integer => _integerNulls!.Contains(true),
        Storage.Number => _numberNulls!.Contains(true),
        Storage.Decimal => _decimalNulls!.Contains(true),
        Storage.Date => _dateNulls!.Contains(true),
        Storage.Time => _timeNulls!.Contains(true),
        Storage.Timestamp => _timestampNulls!.Contains(true),
        Storage.Text => _text!.Contains(null),
        Storage.Node => _node!.Contains(null),
        _ => false,
    };

    internal void FillNulls(bool[] nulls)
    {
        switch (_storage)
        {
            case Storage.Text:
                for (var index = 0; index < _text!.Count; index++)
                {
                    nulls[index] = _text[index] is null;
                }

                break;
            case Storage.Node:
                for (var index = 0; index < _node!.Count; index++)
                {
                    nulls[index] = _node[index] is null;
                }

                break;
            case Storage.Boolean:
                _booleanNulls!.CopyTo(nulls);
                break;
            case Storage.Integer:
                _integerNulls!.CopyTo(nulls);
                break;
            case Storage.Number:
                _numberNulls!.CopyTo(nulls);
                break;
            case Storage.Decimal:
                _decimalNulls!.CopyTo(nulls);
                break;
            case Storage.Date:
                _dateNulls!.CopyTo(nulls);
                break;
            case Storage.Time:
                _timeNulls!.CopyTo(nulls);
                break;
            case Storage.Timestamp:
                _timestampNulls!.CopyTo(nulls);
                break;
        }
    }

    internal void Add(DataValue value)
    {
        if (!CanStore(Kind, value))
        {
            throw Mismatch(value);
        }

        Append(value);
    }

    internal void AddUnchecked(DataValue value) => Append(value);

    public void Set(int index, DataValue value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        if (!CanStore(Kind, value))
        {
            throw Mismatch(value);
        }

        WriteCore(index, value, replace: true);
    }

    public void Insert(int index, DataValue value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);

        if (!CanStore(Kind, value))
        {
            throw Mismatch(value);
        }

        WriteCore(index, value, replace: false);
    }

    public void RemoveAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);

        RemoveCore(index);
    }

    internal void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
    }

    private static Storage Map(DataKind kind) => kind switch
    {
        DataKind.Text => Storage.Text,
        DataKind.Node => Storage.Node,
        DataKind.Boolean => Storage.Boolean,
        DataKind.Integer => Storage.Integer,
        DataKind.Number => Storage.Number,
        DataKind.Decimal => Storage.Decimal,
        DataKind.Date => Storage.Date,
        DataKind.Time => Storage.Time,
        DataKind.Timestamp => Storage.Timestamp,
        DataKind.Null => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A column must have a concrete kind."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown column kind."),
    };

    private void Append(DataValue value)
    {
        switch (_storage)
        {
            case Storage.Text:
                _text!.Add(value.IsNull ? null : value.ToInvariantText());
                break;
            case Storage.Node:
                _node!.Add(value.TryGetNode(out var node) ? node : null);
                break;
            case Storage.Boolean:
                _booleanNulls!.Add(value.IsNull);
                _boolean!.Add(value.TryGetBoolean(out var boolean) && boolean);
                break;
            case Storage.Integer:
                _integerNulls!.Add(value.IsNull);
                _integer!.Add(value.TryGetInteger(out var integer) ? integer : 0L);
                break;
            case Storage.Number:
                _numberNulls!.Add(value.IsNull);
                _number!.Add(value.TryGetNumber(out var number) ? number : 0d);
                break;
            case Storage.Decimal:
                _decimalNulls!.Add(value.IsNull);
                _decimal!.Add(value.TryGetDecimal(out var decimalValue) ? decimalValue : 0m);
                break;
            case Storage.Date:
                _dateNulls!.Add(value.IsNull);
                _date!.Add(value.TryGetDate(out var date) ? date : default);
                break;
            case Storage.Time:
                _timeNulls!.Add(value.IsNull);
                _time!.Add(value.TryGetTime(out var time) ? time : default);
                break;
            case Storage.Timestamp:
                _timestampNulls!.Add(value.IsNull);
                _timestamp!.Add(value.TryGetTimestamp(out var timestamp) ? timestamp : default);
                break;
        }
    }

    private void WriteCore(int index, DataValue value, bool replace)
    {
        switch (_storage)
        {
            case Storage.Text:
                {
                    var text = value.IsNull ? null : value.ToInvariantText();
                    if (replace) { _text![index] = text; } else { _text!.Insert(index, text); }
                    break;
                }

            case Storage.Node:
                {
                    var node = value.TryGetNode(out var nodeValue) ? nodeValue : null;
                    if (replace) { _node![index] = node; } else { _node!.Insert(index, node); }
                    break;
                }

            case Storage.Boolean:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetBoolean(out var boolean) && boolean;
                    if (replace) { _booleanNulls![index] = isNull; _boolean![index] = typed; }
                    else { _booleanNulls!.Insert(index, isNull); _boolean!.Insert(index, typed); }
                    break;
                }

            case Storage.Integer:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetInteger(out var integer) ? integer : 0L;
                    if (replace) { _integerNulls![index] = isNull; _integer![index] = typed; }
                    else { _integerNulls!.Insert(index, isNull); _integer!.Insert(index, typed); }
                    break;
                }

            case Storage.Number:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetNumber(out var number) ? number : 0d;
                    if (replace) { _numberNulls![index] = isNull; _number![index] = typed; }
                    else { _numberNulls!.Insert(index, isNull); _number!.Insert(index, typed); }
                    break;
                }

            case Storage.Decimal:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetDecimal(out var decimalValue) ? decimalValue : 0m;
                    if (replace) { _decimalNulls![index] = isNull; _decimal![index] = typed; }
                    else { _decimalNulls!.Insert(index, isNull); _decimal!.Insert(index, typed); }
                    break;
                }

            case Storage.Date:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetDate(out var date) ? date : default;
                    if (replace) { _dateNulls![index] = isNull; _date![index] = typed; }
                    else { _dateNulls!.Insert(index, isNull); _date!.Insert(index, typed); }
                    break;
                }

            case Storage.Time:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetTime(out var time) ? time : default;
                    if (replace) { _timeNulls![index] = isNull; _time![index] = typed; }
                    else { _timeNulls!.Insert(index, isNull); _time!.Insert(index, typed); }
                    break;
                }

            case Storage.Timestamp:
                {
                    var isNull = value.IsNull;
                    var typed = value.TryGetTimestamp(out var timestamp) ? timestamp : default;
                    if (replace) { _timestampNulls![index] = isNull; _timestamp![index] = typed; }
                    else { _timestampNulls!.Insert(index, isNull); _timestamp!.Insert(index, typed); }
                    break;
                }
        }
    }

    private void RemoveCore(int index)
    {
        switch (_storage)
        {
            case Storage.Text:
                _text!.RemoveAt(index);
                break;
            case Storage.Node:
                _node!.RemoveAt(index);
                break;
            case Storage.Boolean:
                _booleanNulls!.RemoveAt(index);
                _boolean!.RemoveAt(index);
                break;
            case Storage.Integer:
                _integerNulls!.RemoveAt(index);
                _integer!.RemoveAt(index);
                break;
            case Storage.Number:
                _numberNulls!.RemoveAt(index);
                _number!.RemoveAt(index);
                break;
            case Storage.Decimal:
                _decimalNulls!.RemoveAt(index);
                _decimal!.RemoveAt(index);
                break;
            case Storage.Date:
                _dateNulls!.RemoveAt(index);
                _date!.RemoveAt(index);
                break;
            case Storage.Time:
                _timeNulls!.RemoveAt(index);
                _time!.RemoveAt(index);
                break;
            case Storage.Timestamp:
                _timestampNulls!.RemoveAt(index);
                _timestamp!.RemoveAt(index);
                break;
        }
    }

    private ArgumentException Mismatch(DataValue value) =>
        new($"A {value.Kind} value cannot be stored in the {Kind} column '{Name}'.", nameof(value));
}
