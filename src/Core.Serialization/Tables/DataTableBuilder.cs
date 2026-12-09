// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Values;

namespace Core.Serialization.Tables;

public sealed class DataTableBuilder
{
    private readonly string _name;
    private readonly List<DataField> _fields = [];
    private readonly List<DataValue[]> _rows = [];

    private DataTableBuilder(string name)
    {
        _name = name;
    }

    public static DataTableBuilder Create(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new DataTableBuilder(name);
    }

    public DataTableBuilder Column(string name, DataKind kind)
    {
        _fields.Add(new DataField(name, kind));

        return this;
    }

    public DataTableBuilder Row(params DataValue[] values)
    {
        ArgumentNullException.ThrowIfNull(values);

        _rows.Add(values);

        return this;
    }

    public DataTable Build()
    {
        var table = new DataTable(_name, new DataSchema(_fields));

        foreach (var row in _rows)
        {
            table.AddRow(row);
        }

        return table;
    }
}
