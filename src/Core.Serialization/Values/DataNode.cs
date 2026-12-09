// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Values;

public sealed class DataNode
{
    private readonly DataValue _value;
    private readonly IReadOnlyList<DataNode>? _items;
    private readonly IReadOnlyList<DataProperty>? _properties;

    private DataNode(
        DataNodeKind kind,
        DataValue value,
        IReadOnlyList<DataNode>? items,
        IReadOnlyList<DataProperty>? properties)
    {
        Kind = kind;
        _value = value;
        _items = items;
        _properties = properties;
    }

    public DataNodeKind Kind { get; }

    public DataValue Value => Kind == DataNodeKind.Scalar
        ? _value
        : throw new InvalidOperationException($"A {Kind} node has no scalar value.");

    public IReadOnlyList<DataNode> Items => Kind == DataNodeKind.List
        ? _items!
        : throw new InvalidOperationException($"A {Kind} node has no items.");

    public IReadOnlyList<DataProperty> Properties => Kind == DataNodeKind.Map
        ? _properties!
        : throw new InvalidOperationException($"A {Kind} node has no properties.");

    public static DataNode Scalar(DataValue value) => new(DataNodeKind.Scalar, value, null, null);

    public static DataNode List(IEnumerable<DataNode> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return new DataNode(DataNodeKind.List, default, [.. items], null);
    }

    public static DataNode Map(IEnumerable<DataProperty> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);

        return new DataNode(DataNodeKind.Map, default, null, [.. properties]);
    }

    public bool TryGetProperty(string name, out DataNode? value)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (Kind == DataNodeKind.Map)
        {
            foreach (var property in _properties!)
            {
                if (string.Equals(property.Name, name, StringComparison.Ordinal))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = null;
        return false;
    }

    public override string ToString()
    {
        string text = string.Empty;

        switch (Kind)
        {
            case DataNodeKind.Scalar:
                text = _value.ToString();
                break;
            case DataNodeKind.List:
                text = $"List({_items!.Count})";
                break;
            case DataNodeKind.Map:
                text = $"Map({_properties!.Count})";
                break;
        }

        return text;
    }
}
