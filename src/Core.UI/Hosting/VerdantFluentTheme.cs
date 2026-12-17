// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Core.UI.Hosting;

internal static class VerdantFluentTheme
{
    public static FluentTheme Create()
    {
        var theme = new FluentTheme();
        theme.Palettes.Add(ThemeVariant.Light, Light());
        theme.Palettes.Add(ThemeVariant.Dark, Dark());
        return theme;
    }

    private static ColorPaletteResources Light() => new()
    {
        Accent = Color.Parse("#047857"),
        AltHigh = Color.Parse("#FFFFFF"),
        AltLow = Color.Parse("#F7F8F6"),
        AltMedium = Color.Parse("#FFFFFF"),
        AltMediumHigh = Color.Parse("#FFFFFF"),
        AltMediumLow = Color.Parse("#FFFFFF"),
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
        ChromeMediumLow = Color.Parse("#FFFFFF"),
        ErrorText = Color.Parse("#B3261E"),
        ListLow = Color.Parse("#ECF4F0"),
        ListMedium = Color.Parse("#BFE6D4"),
        RegionColor = Color.Parse("#F7F8F6"),
    };

    private static ColorPaletteResources Dark() => new()
    {
        Accent = Color.Parse("#6EE7B7"),
        AltHigh = Color.Parse("#020D09"),
        AltLow = Color.Parse("#0E1815"),
        AltMedium = Color.Parse("#0E1815"),
        AltMediumHigh = Color.Parse("#0E1815"),
        AltMediumLow = Color.Parse("#14231F"),
        BaseHigh = Color.Parse("#E6F1EC"),
        BaseLow = Color.Parse("#27403A"),
        BaseMedium = Color.Parse("#A3B8B0"),
        BaseMediumHigh = Color.Parse("#E6F1EC"),
        BaseMediumLow = Color.Parse("#5F7A71"),
        ChromeAltLow = Color.Parse("#E6F1EC"),
        ChromeDisabledHigh = Color.Parse("#27403A"),
        ChromeDisabledLow = Color.Parse("#5F7A71"),
        ChromeGray = Color.Parse("#A3B8B0"),
        ChromeHigh = Color.Parse("#27403A"),
        ChromeLow = Color.Parse("#0E1815"),
        ChromeMedium = Color.Parse("#14231F"),
        ChromeMediumLow = Color.Parse("#1E332D"),
        ErrorText = Color.Parse("#F2A29B"),
        ListLow = Color.Parse("#1E332D"),
        ListMedium = Color.Parse("#1F4D40"),
        RegionColor = Color.Parse("#0E1815"),
    };
}
