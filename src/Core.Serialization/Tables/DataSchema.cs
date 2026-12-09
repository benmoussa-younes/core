// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Serialization.Values;

namespace Core.Serialization.Tables;

public sealed class DataSchema
{
    private readonly DataField[] _fields;
    private readonly Dictionary<string, int> _indexByName;

    public DataSchema(IEnumerable<DataField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        _fields = [.. fields];
        _indexByName = new Dictionary<string, int>(_fields.Length, StringComparer.Ordinal);

        for (var index = 0; index < _fields.Length; index++)
        {
            if (!_indexByName.TryAdd(_fields[index].Name, index))
            {
                throw new ArgumentException($"A field named '{_fields[index].Name}' appears more than once.", nameof(fields));
            }
        }
    }

    public static DataSchema Empty { get; } = new([]);

    public int Count => _fields.Length;

    public IReadOnlyList<DataField> Fields => _fields;

    public DataField this[int index] => _fields[index];

    public bool TryGetIndex(string name, out int index)
    {
        ArgumentNullException.ThrowIfNull(name);

        return _indexByName.TryGetValue(name, out index);
    }

    public DataKind KindOf(int index) => _fields[index].Kind;
}
