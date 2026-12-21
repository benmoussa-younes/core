// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Core.UI.Adwaita;

namespace Core.UI.Hosting;

internal static class VerdantFluentTheme
{
    public static FluentTheme Create()
    {
        var theme = new FluentTheme();
        var light = Light();
        var dark = Dark();
        theme.Palettes.Add(ThemeVariant.Light, light);
        theme.Palettes.Add(ThemeVariant.Dark, dark);
        Apply(theme, AccentTone.ForLight(AccentTone.DefaultLightAccent), AccentTone.ForDark(AccentTone.DefaultDarkAccent));
        return theme;
    }

    public static void Apply(FluentTheme? theme, AccentTones light, AccentTones dark)
    {
        if (theme is null)
        {
            return;
        }

        if (theme.Palettes.TryGetValue(ThemeVariant.Light, out var lightPalette))
        {
            lightPalette.Accent = light.Accent;
            lightPalette.ListLow = light.Wash;
            lightPalette.ListMedium = light.Selection;
        }

        if (theme.Palettes.TryGetValue(ThemeVariant.Dark, out var darkPalette))
        {
            darkPalette.Accent = dark.Accent;
            darkPalette.ListLow = dark.Wash;
            darkPalette.ListMedium = dark.Selection;
        }
    }

    private static ColorPaletteResources Light() => new()
    {
        Accent = Color.Parse("#047857"),
        AltHigh = Color.Parse("#FBFCFA"),
        AltLow = Color.Parse("#F7F8F6"),
        AltMedium = Color.Parse("#FBFCFA"),
        AltMediumHigh = Color.Parse("#FBFCFA"),
        AltMediumLow = Color.Parse("#FBFCFA"),
        BaseHigh = Color.Parse("#14201C"),
        BaseLow = Color.Parse("#D5DDD9"),
        BaseMedium = Color.Parse("#4A5A54"),
        BaseMediumHigh = Color.Parse("#14201C"),
        BaseMediumLow = Color.Parse("#7D8D86"),
        ChromeAltLow = Color.Parse("#14201C"),
        ChromeDisabledHigh = Color.Parse("#D5DDD9"),
        ChromeDisabledLow = Color.Parse("#7D8D86"),
        ChromeGray = Color.Parse("#4A5A54"),
        ChromeHigh = Color.Parse("#ECF4F0"),
        ChromeLow = Color.Parse("#F7F8F6"),
        ChromeMedium = Color.Parse("#ECF4F0"),
        ChromeMediumLow = Color.Parse("#FBFCFA"),
        ErrorText = Color.Parse("#B3261E"),
        ListLow = Color.Parse("#ECF4F0"),
        ListMedium = Color.Parse("#BFE6D4"),
        RegionColor = Color.Parse("#F7F8F6"),
    };

    private static ColorPaletteResources Dark() => new()
    {
        Accent = Color.Parse("#6FC7A6"),
        AltHigh = Color.Parse("#2E4039"),
        AltLow = Color.Parse("#1A2622"),
        AltMedium = Color.Parse("#1F2C27"),
        AltMediumHigh = Color.Parse("#263630"),
        AltMediumLow = Color.Parse("#2A3B34"),
        BaseHigh = Color.Parse("#DCE8E2"),
        BaseLow = Color.Parse("#3A4F47"),
        BaseMedium = Color.Parse("#A6BAB2"),
        BaseMediumHigh = Color.Parse("#DCE8E2"),
        BaseMediumLow = Color.Parse("#708A80"),
        ChromeAltLow = Color.Parse("#DCE8E2"),
        ChromeDisabledHigh = Color.Parse("#3A4F47"),
        ChromeDisabledLow = Color.Parse("#708A80"),
        ChromeGray = Color.Parse("#A6BAB2"),
        ChromeHigh = Color.Parse("#3A4F47"),
        ChromeLow = Color.Parse("#1A2622"),
        ChromeMedium = Color.Parse("#22302B"),
        ChromeMediumLow = Color.Parse("#2A3B34"),
        ErrorText = Color.Parse("#F2A29B"),
        ListLow = Color.Parse("#2A3B34"),
        ListMedium = Color.Parse("#2A5A4B"),
        RegionColor = Color.Parse("#1A2622"),
    };
}
