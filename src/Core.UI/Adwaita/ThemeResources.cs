// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;

namespace Core.UI.Adwaita;

public static class ThemeResources
{
    public static IBrush ResolveBrush(string key) => ThemeBrushes.Resolve(key);

    public static Color ResolveColor(string key) => Resolve<Color>(key);

    internal static Color ResolveColor(string key, ThemeVariant variant) => Resolve<Color>(key, variant);

    public static double ResolveDouble(string key) => Resolve<double>(key);

    public static CornerRadius ResolveCornerRadius(string key) => Resolve<CornerRadius>(key);

    public static FontFamily ResolveFontFamily(string key) => Resolve<FontFamily>(key);

    public static void Bind(AvaloniaObject target, AvaloniaProperty property, string key)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentException.ThrowIfNullOrEmpty(key);

        target.Bind(property, new DynamicResourceExtension(key));
    }

    private static T Resolve<T>(string key, ThemeVariant? variant = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        if (Application.Current is { } application
            && application.TryFindResource(key, variant ?? application.ActualThemeVariant, out var value))
        {
            if (value is T typed)
            {
                return typed;
            }
        }

        throw new KeyNotFoundException(
            $"The theme key '{key}' is not defined. Include the shared Themes/Tokens.axaml and name an existing token.");
    }
}
