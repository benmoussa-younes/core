// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Values;

namespace Core.Serialization.Tables;

public readonly struct DataRow
{
    private readonly DataTable _table;

    public DataRow(DataTable table, int index)
    {
        ArgumentNullException.ThrowIfNull(table);

        _table = table;
        Index = index;
    }

    public DataTable Table => _table;

    public int Index { get; }

    public int Count => _table.ColumnCount;

    public DataValue this[int column] => _table.Column(column).Get(Index);

    public bool TryGetValue(string name, out DataValue value)
    {
        if (_table.TryGetColumnIndex(name, out var column))
        {
            value = _table.Column(column).Get(Index);
            return true;
        }

        value = DataValue.Null;
        return false;
    }
}
