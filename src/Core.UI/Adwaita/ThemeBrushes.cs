// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Core.UI.Adwaita;

internal static class ThemeBrushes
{
    internal static IBrush Resolve(string key)
    {
        return Resolve(key, Application.Current?.ActualThemeVariant ?? ThemeVariant.Default);
    }

    internal static IBrush Resolve(string key, ThemeVariant? variant)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        if (Application.Current is not { } application)
        {
            return Brushes.Transparent;
        }

        if (application.TryFindResource(key, variant, out var value) && value is IBrush brush)
        {
            return brush;
        }

        throw new KeyNotFoundException(
            $"The theme key '{key}' is not defined. Include the shared Themes/Tokens.axaml and name an existing token.");
    }
}
