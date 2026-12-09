// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;

namespace Core.UI.Adwaita;

public sealed record AccentDefinition(string Key, string Label)
{
    public Color Color => ThemeResources.ResolveColor(Key);
}
