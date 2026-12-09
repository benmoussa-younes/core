// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Values;

namespace Core.Serialization.Tables;

public sealed class DataTable
{
    private DataColumn[] _columns;
    private int _rowCount;

    public DataTable(string name, DataSchema schema)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(schema);

        Name = name;
        Schema = schema;
        _columns = new DataColumn[schema.Count];

        for (var index = 0; index < schema.Count; index++)
        {
            _columns[index] = new DataColumn(schema[index].Name, schema[index].Kind);
        }
    }

    public string Name { get; }

    public DataSchema Schema { get; private set; }

    public int ColumnCount => _columns.Length;

    public int RowCount => _rowCount;

    public DataColumn Column(int index) => _columns[index];

    public bool TryGetColumnIndex(string name, out int index) => Schema.TryGetIndex(name, out index);

    public bool TryGetColumn(string name, out DataColumn? column)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (Schema.TryGetIndex(name, out var index))
        {
            column = _columns[index];
            return true;
        }

        column = null;
        return false;
    }

    public DataValue this[int row, int column] => _columns[column].Get(row);

    public void SetCell(int row, int column, DataValue value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, _rowCount);
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, _columns.Length);

        _columns[column].Set(row, value);
    }

    public DataRow GetRow(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _rowCount);

        return new DataRow(this, index);
    }

    public void AddRow(ReadOnlySpan<DataValue> values)
    {
        ValidateRow(values);

        for (var index = 0; index < _columns.Length; index++)
        {
            _columns[index].AddUnchecked(values[index]);
        }

        _rowCount++;
    }

    public void InsertRow(int index, ReadOnlySpan<DataValue> values)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _rowCount);
        ValidateRow(values);

        for (var column = 0; column < _columns.Length; column++)
        {
            _columns[column].Insert(index, values[column]);
        }

        _rowCount++;
    }

    public void RemoveRow(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _rowCount);

        for (var column = 0; column < _columns.Length; column++)
        {
            _columns[column].RemoveAt(index);
        }

        _rowCount--;
    }

    public void AddColumn(DataField field)
    {
        var column = CreatePaddedColumn(field);
        var columns = new DataColumn[_columns.Length + 1];
        Array.Copy(_columns, columns, _columns.Length);
        columns[^1] = column;
        Commit(columns);
    }

    public void InsertColumn(int index, DataField field)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, _columns.Length);

        var columns = new DataColumn[_columns.Length + 1];

        for (var source = 0; source < index; source++)
        {
            columns[source] = _columns[source];
        }

        columns[index] = CreatePaddedColumn(field);

        for (var source = index; source < _columns.Length; source++)
        {
            columns[source + 1] = _columns[source];
        }

        Commit(columns);
    }

    public void RemoveColumnAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _columns.Length);

        var columns = new DataColumn[_columns.Length - 1];
        var target = 0;

        for (var source = 0; source < _columns.Length; source++)
        {
            if (source != index)
            {
                columns[target++] = _columns[source];
            }
        }

        Commit(columns);
    }

    public void RenameColumn(int index, string name)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _columns.Length);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var fields = CurrentFields();
        fields[index] = new DataField(name, _columns[index].Kind);

        var schema = new DataSchema(fields);
        _columns[index].Rename(name);
        Schema = schema;
    }

    public void MoveColumn(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, _columns.Length);
        ArgumentOutOfRangeException.ThrowIfNegative(to);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(to, _columns.Length);

        if (from == to)
        {
            return;
        }

        var columns = new DataColumn[_columns.Length];
        var target = 0;

        for (var source = 0; source < _columns.Length; source++)
        {
            if (source == from)
            {
                continue;
            }

            if (target == to)
            {
                target++;
            }

            columns[target++] = _columns[source];
        }

        columns[to] = _columns[from];
        Commit(columns);
    }

    public void ReplaceColumnAt(int index, DataField field, ReadOnlySpan<DataValue> values)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _columns.Length);

        if (values.Length != _rowCount)
        {
            throw new ArgumentException(
                $"A column of {values.Length} values does not match the {_rowCount} rows of '{Name}'.",
                nameof(values));
        }

        for (var row = 0; row < values.Length; row++)
        {
            if (!DataColumn.CanStore(field.Kind, values[row]))
            {
                throw new ArgumentException(
                    $"A {values[row].Kind} value cannot be stored in the {field.Kind} column '{field.Name}'.",
                    nameof(values));
            }
        }

        var column = new DataColumn(field.Name, field.Kind);

        for (var row = 0; row < values.Length; row++)
        {
            column.AddUnchecked(values[row]);
        }

        var columns = new DataColumn[_columns.Length];
        Array.Copy(_columns, columns, _columns.Length);
        columns[index] = column;
        Commit(columns);
    }

    private void ValidateRow(ReadOnlySpan<DataValue> values)
    {
        if (values.Length != _columns.Length)
        {
            throw new ArgumentException(
                $"A row of {values.Length} values does not match the {_columns.Length} columns of '{Name}'.",
                nameof(values));
        }

        for (var index = 0; index < _columns.Length; index++)
        {
            if (!DataColumn.CanStore(_columns[index].Kind, values[index]))
            {
                throw new ArgumentException(
                    $"A {values[index].Kind} value cannot be stored in the {_columns[index].Kind} column '{_columns[index].Name}'.",
                    nameof(values));
            }
        }
    }

    private DataColumn CreatePaddedColumn(DataField field)
    {
        var column = new DataColumn(field.Name, field.Kind);

        for (var row = 0; row < _rowCount; row++)
        {
            column.AddUnchecked(DataValue.Null);
        }

        return column;
    }

    private DataField[] CurrentFields()
    {
        var fields = new DataField[_columns.Length];

        for (var index = 0; index < _columns.Length; index++)
        {
            fields[index] = new DataField(_columns[index].Name, _columns[index].Kind);
        }

        return fields;
    }

    private void Commit(DataColumn[] columns)
    {
        var fields = new DataField[columns.Length];

        for (var index = 0; index < columns.Length; index++)
        {
            fields[index] = new DataField(columns[index].Name, columns[index].Kind);
        }

        var schema = new DataSchema(fields);
        _columns = columns;
        Schema = schema;
    }
}
