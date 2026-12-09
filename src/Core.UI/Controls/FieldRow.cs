// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Core.UI.Controls;

public sealed class FieldRow : Grid
{
    public const double DefaultLabelWidth = 160;

    public FieldRow(string label, Control field)
        : this(label, field, DefaultLabelWidth)
    {
    }

    public FieldRow(string label, Control field, double labelWidth)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(field);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(labelWidth);

        ColumnDefinitions = new ColumnDefinitions
        {
            new ColumnDefinition(new GridLength(labelWidth)),
            new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
        };

        var caption = new TextBlock
        {
            Text = label,
            Classes = { "muted" },
            Margin = new Thickness(0, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };

        SetColumn(caption, 0);
        SetColumn(field, 1);

        Children.Add(caption);
        Children.Add(field);
    }
}
