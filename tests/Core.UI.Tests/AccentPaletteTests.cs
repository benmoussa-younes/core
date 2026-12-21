// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;
using Avalonia.Styling;
using Core.UI.Adwaita;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class AccentPaletteTests
{
    [Fact]
    public void The_palette_is_ordered_and_first_is_the_default()
    {
        Assert.Equal(6, AccentPalette.Catalog.Count);
        Assert.Equal("AccentEmerald", AccentPalette.Catalog[0].Key);
        Assert.Equal("Emerald", AccentPalette.Catalog[0].Label);
    }

    [Fact]
    public void It_finds_a_key_and_rejects_an_unknown_one()
    {
        var found = AccentPalette.Find("AccentCyan");

        Assert.NotNull(found);
        Assert.Equal("Cyan", found.Label);
        Assert.Null(AccentPalette.Find("AccentNope"));
        Assert.Throws<ArgumentException>(() => AccentPalette.Find(string.Empty));
    }

    [Fact]
    public async Task An_entry_resolves_its_colour_from_the_resources()
    {
        var values = await Headless.Dispatch(() => new
        {
            Entry = AccentPalette.Find("AccentBlue")!.Color,
            Current = ThemeResources.ResolveColor("AccentBlue"),
            Light = ThemeResources.ResolveColor("AccentBlue", ThemeVariant.Light),
            Dark = ThemeResources.ResolveColor("AccentBlue", ThemeVariant.Dark),
        });

        Assert.Equal(Color.Parse("#1B5E9E"), values.Light);
        Assert.Equal(Color.Parse("#76B4EE"), values.Dark);
        Assert.Equal(values.Current, values.Entry);
        Assert.Contains(values.Entry, new[] { values.Light, values.Dark });
    }

    [Fact]
    public async Task Every_catalog_entry_has_a_distinct_light_and_dark_colour()
    {
        var values = await Headless.Dispatch(() => AccentPalette.Catalog
            .Select(entry => (
                entry.Key,
                Light: ThemeResources.ResolveColor(entry.Key, ThemeVariant.Light),
                Dark: ThemeResources.ResolveColor(entry.Key, ThemeVariant.Dark)))
            .ToList());

        Assert.Equal(AccentPalette.Catalog.Count, values.Count);
        Assert.All(values, row =>
        {
            Assert.NotEqual(row.Light, row.Dark);
            Assert.NotEqual(default, row.Light);
            Assert.NotEqual(default, row.Dark);
        });
    }
}
