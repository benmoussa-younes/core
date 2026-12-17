// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Core.UI.Themes;

public sealed partial class VerdantResources : ResourceDictionary
{
    public VerdantResources()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
