// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Values;

namespace Core.Serialization.Tables;

internal struct ColumnKindAccumulator
{
    private bool _node;
    private bool _boolean;
    private bool _integer;
    private bool _number;
    private bool _decimal;
    private bool _date;
    private bool _time;
    private bool _timestamp;
    private bool _text;

    internal void Add(DataKind kind)
    {
        switch (kind)
        {
            case DataKind.Null:
                break;
            case DataKind.Node:
                _node = true;
                break;
            case DataKind.Boolean:
                _boolean = true;
                break;
            case DataKind.Integer:
                _integer = true;
                break;
            case DataKind.Number:
                _number = true;
                break;
            case DataKind.Decimal:
                _decimal = true;
                break;
            case DataKind.Date:
                _date = true;
                break;
            case DataKind.Time:
                _time = true;
                break;
            case DataKind.Timestamp:
                _timestamp = true;
                break;
            default:
                _text = true;
                break;
        }
    }

    internal DataKind Resolve()
    {
        if (_node)
        {
            return DataKind.Node;
        }

        if (_text)
        {
            return DataKind.Text;
        }

        var numeric = _integer || _number || _decimal;
        var temporal = _date || _time || _timestamp;

        if (_boolean)
        {
            return numeric || temporal ? DataKind.Text : DataKind.Boolean;
        }

        if (numeric && temporal)
        {
            return DataKind.Text;
        }

        if (_timestamp)
        {
            return DataKind.Timestamp;
        }

        if (_date && _time)
        {
            return DataKind.Text;
        }

        if (_date)
        {
            return DataKind.Date;
        }

        if (_time)
        {
            return DataKind.Time;
        }

        if (_decimal)
        {
            return DataKind.Decimal;
        }

        if (_number)
        {
            return DataKind.Number;
        }

        return _integer ? DataKind.Integer : DataKind.Text;
    }
}
