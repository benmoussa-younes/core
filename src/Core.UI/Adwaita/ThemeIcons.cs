// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Core.UI.Adwaita;

internal static class ThemeIcons
{
    internal static Geometry? Resolve(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        return Application.Current is { } application
            && application.TryFindResource(key, out var value)
            && value is Geometry geometry
            ? geometry
            : null;
    }
}
