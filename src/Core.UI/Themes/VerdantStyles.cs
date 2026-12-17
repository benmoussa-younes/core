// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Core.UI.Themes;

public sealed partial class VerdantStyles : Styles
{
    public VerdantStyles()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
