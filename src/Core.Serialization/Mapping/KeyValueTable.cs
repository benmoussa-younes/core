// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Mapping;

using Core.Serialization.Tables;
using Core.Serialization.Values;

public static class KeyValueTable
{
    public const string KeyColumnName = "key";

    public const string ValueColumnName = "value";

    public static DataTable Create(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return new DataTable(
            name,
            new DataSchema([new DataField(KeyColumnName, DataKind.Text), new DataField(ValueColumnName, DataKind.Text)]));
    }

    public static bool TryGetValue(DataTable table, string key, out string value)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(key);

        for (var row = 0; row < table.RowCount; row++)
        {
            if (Matches(table, row, key))
            {
                value = Text(table[row, 1]);
                return true;
            }
        }

        value = string.Empty;
        return false;
    }

    public static IReadOnlyList<string> GetValues(DataTable table, string key)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(key);

        var values = new List<string>();

        for (var row = 0; row < table.RowCount; row++)
        {
            if (Matches(table, row, key))
            {
                values.Add(Text(table[row, 1]));
            }
        }

        return values;
    }

    private static bool Matches(DataTable table, int row, string key) =>
        table.ColumnCount >= 2 &&
        string.Equals(Text(table[row, 0]), key, StringComparison.Ordinal);

    private static string Text(DataValue value) => value.IsNull ? string.Empty : value.ToInvariantText();
}
