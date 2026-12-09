// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Controls;

namespace Core.UI.Controls;

public sealed class Card : Border
{
    public Card()
    {
        Classes.Add("card");
    }

    public Card(Control content)
        : this()
    {
        ArgumentNullException.ThrowIfNull(content);

        Child = content;
    }

    public Card(string heading, params Control[] rows)
        : this()
    {
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(rows);

        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(new TextBlock { Text = heading, Classes = { "heading" } });

        foreach (var row in rows)
        {
            stack.Children.Add(row);
        }

        Child = stack;
    }
}
