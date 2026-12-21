// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Core.UI.Adwaita;
using Core.UI.Hosting;
using Core.Mvp.Services;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class CoreApplicationTests
{
    [Fact]
    public async Task It_names_the_app_and_loads_fluent()
    {
        await Headless.Dispatch(() =>
        {
            var application = new TestApplication();

            application.Initialize();

            Assert.Equal("core-test", application.Name);
            Assert.Contains(application.Styles, style => style is FluentTheme);
        });
    }

    [Fact]
    public void The_builder_sets_the_application_id()
    {
        Assert.NotNull(CoreAppBuilder.Configure<TestApplication>("core-test"));
        Assert.Throws<ArgumentException>(() => CoreAppBuilder.Configure<TestApplication>(string.Empty));
        Assert.Throws<ArgumentException>(() => CoreAppBuilder.Configure<TestApplication>(" "));
    }

    [Fact]
    public void The_startup_variant_is_dark_when_the_platform_cannot_report_one()
    {
        Assert.Equal(ThemeVariant.Dark, CoreApplication.StartupVariant(null));
        Assert.Equal(ThemeVariant.Default, CoreApplication.StartupVariant(PlatformThemeVariant.Light));
        Assert.Equal(ThemeVariant.Default, CoreApplication.StartupVariant(PlatformThemeVariant.Dark));
    }

    [Fact]
    public async Task Initialization_selects_the_theme_variant()
    {
        var (requested, platformVariant) = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.OnFrameworkInitializationCompleted();

            return (application.RequestedThemeVariant, application.PlatformSettings?.GetColorValues().ThemeVariant);
        });

        var expected = platformVariant is null ? ThemeVariant.Dark : ThemeVariant.Default;

        Assert.Equal(expected, requested);
    }

    [Fact]
    public async Task The_accent_can_be_overridden()
    {
        var result = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.SetAccent(Color.Parse("#10B981"));

            return new
            {
                LightPrimary = Resolve(application, "PrimaryBrush", ThemeVariant.Light),
                DarkPrimary = Resolve(application, "PrimaryBrush", ThemeVariant.Dark),
                LightOnPrimary = Resolve(application, "PrimaryForegroundBrush", ThemeVariant.Light),
                DarkOnPrimary = Resolve(application, "PrimaryForegroundBrush", ThemeVariant.Dark),
                LightSelected = Resolve(application, "SelectedBrush", ThemeVariant.Light),
                DarkSelected = Resolve(application, "SelectedBrush", ThemeVariant.Dark),
            };
        });

        Assert.NotEqual(result.LightPrimary, result.DarkPrimary);
        Assert.NotEqual(result.LightSelected, result.DarkSelected);
        Assert.True(ContrastRatio(result.LightPrimary, result.LightOnPrimary) >= 4.5);
        Assert.True(ContrastRatio(result.DarkPrimary, result.DarkOnPrimary) >= 4.5);
    }

    [Fact]
    public async Task Every_palette_accent_has_an_accessible_foreground_and_distinct_variants()
    {
        var rows = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            var result = new List<(string Key, ThemeVariant Variant, Color Accent, Color Strong, Color Text, Color Foreground, Color Wash, Color Hover, Color Selection)>();

            foreach (var entry in AccentPalette.Catalog)
            {
                application.ApplyAccent(entry.Key);
                foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                {
                    result.Add((
                        entry.Key,
                        variant,
                        Resolve(application, "AccentBrush", variant),
                        Resolve(application, "AccentStrongBrush", variant),
                        Resolve(application, "AccentTextBrush", variant),
                        Resolve(application, "OnAccentBrush", variant),
                        Resolve(application, "AccentWashBrush", variant),
                        Resolve(application, "HoverBrush", variant),
                        Resolve(application, "SelectionBrush", variant)));
                }
            }

            application.ApplyAccent("AccentEmerald");
            return result;
        });

        foreach (var row in rows)
        {
            var surface = row.Variant == ThemeVariant.Light
                ? Color.Parse("#FBFCFA")
                : Color.Parse("#22302B");
            Assert.True(ContrastRatio(row.Accent, row.Foreground) >= 4.5, $"{row.Key} {row.Variant} on-accent");
            Assert.True(ContrastRatio(row.Accent, surface) >= 4.5, $"{row.Key} {row.Variant} accent on surface");
            Assert.True(ContrastRatio(row.Strong, surface) >= 4.5, $"{row.Key} {row.Variant} strong on surface");
            Assert.True(ContrastRatio(row.Text, surface) >= 4.5, $"{row.Key} {row.Variant} text on surface");
        }

        foreach (var group in rows.GroupBy(row => row.Key))
        {
            var light = group.First(row => row.Variant == ThemeVariant.Light);
            var dark = group.First(row => row.Variant == ThemeVariant.Dark);
            Assert.NotEqual(light.Accent, dark.Accent);
            Assert.NotEqual(light.Strong, dark.Strong);
            Assert.NotEqual(light.Wash, dark.Wash);
            Assert.NotEqual(light.Hover, dark.Hover);
            Assert.NotEqual(light.Selection, dark.Selection);
        }
    }

    [Fact]
    public async Task Applying_a_palette_accent_updates_every_accent_token_in_both_variants()
    {
        string[] keys =
        [
            "AccentBrush", "AccentStrongBrush", "AccentWashBrush", "AccentTextBrush",
            "FocusBrush", "HoverBrush", "SelectionBrush", "PrimaryBrush", "HighlightBrush",
            "SelectedBrush", "CodeAccentBrush", "DatePickerButtonBackground",
            "DatePickerButtonBackgroundPointerOver", "DatePickerButtonBackgroundPressed",
            "DatePickerFlyoutPresenterHighlightFill", "TimePickerButtonBackground",
            "TimePickerButtonBackgroundPointerOver", "TimePickerButtonBackgroundPressed",
            "TimePickerFlyoutPresenterHighlightFill", "ScrollBarTrackFillPointerOver",
            "ScrollBarButtonBackgroundPointerOver", "ScrollBarButtonBackgroundPressed",
        ];

        var differences = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.ApplyAccent("AccentEmerald");
            var defaults = new Dictionary<(ThemeVariant Variant, string Key), Color>();

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                foreach (var key in keys)
                {
                    defaults[(variant, key)] = Resolve(application, key, variant);
                }
            }

            var failures = new List<string>();
            foreach (var entry in AccentPalette.Catalog)
            {
                if (entry.Key == "AccentEmerald")
                {
                    continue;
                }

                application.ApplyAccent(entry.Key);
                foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                {
                    foreach (var key in keys)
                    {
                        if (Resolve(application, key, variant) == defaults[(variant, key)])
                        {
                            failures.Add($"{entry.Key} {variant}:{key}");
                        }
                    }
                }
            }

            application.ApplyAccent("AccentEmerald");
            return failures;
        });

        Assert.Empty(differences);
    }

    [Fact]
    public async Task The_accent_updates_the_shared_tokens_and_the_fluent_palette()
    {
        var result = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.SetAccent(Color.Parse("#3B82F6"));

            var theme = Assert.IsType<FluentTheme>(application.Styles.OfType<FluentTheme>().First());
            return new
            {
                LightAccent = Resolve(application, "AccentBrush", ThemeVariant.Light),
                LightFocus = Resolve(application, "FocusBrush", ThemeVariant.Light),
                LightOnAccent = Resolve(application, "OnAccentBrush", ThemeVariant.Light),
                LightWash = Resolve(application, "AccentWashBrush", ThemeVariant.Light),
                LightSelection = Resolve(application, "SelectionBrush", ThemeVariant.Light),
                DarkAccent = Resolve(application, "AccentBrush", ThemeVariant.Dark),
                DarkFocus = Resolve(application, "FocusBrush", ThemeVariant.Dark),
                DarkOnAccent = Resolve(application, "OnAccentBrush", ThemeVariant.Dark),
                DarkWash = Resolve(application, "AccentWashBrush", ThemeVariant.Dark),
                DarkSelection = Resolve(application, "SelectionBrush", ThemeVariant.Dark),
                LightPalette = theme.Palettes[ThemeVariant.Light],
                DarkPalette = theme.Palettes[ThemeVariant.Dark],
            };
        });

        Assert.NotEqual(result.LightAccent, result.DarkAccent);
        Assert.Equal(result.LightAccent, result.LightFocus);
        Assert.Equal(result.DarkAccent, result.DarkFocus);
        Assert.True(ContrastRatio(result.LightAccent, result.LightOnAccent) >= 4.5);
        Assert.True(ContrastRatio(result.DarkAccent, result.DarkOnAccent) >= 4.5);
        Assert.Equal(result.LightAccent, result.LightPalette.Accent);
        Assert.Equal(result.DarkAccent, result.DarkPalette.Accent);
        Assert.Equal(result.LightWash, result.LightPalette.ListLow);
        Assert.Equal(result.LightSelection, result.LightPalette.ListMedium);
        Assert.Equal(result.DarkWash, result.DarkPalette.ListLow);
        Assert.Equal(result.DarkSelection, result.DarkPalette.ListMedium);
    }

    [Fact]
    public async Task Applying_emerald_restores_the_default_verdant_pair()
    {
        var values = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.ApplyAccent("AccentBlue");
            application.ApplyAccent("AccentEmerald");

            return (
                Resolve(application, "AccentBrush", ThemeVariant.Light),
                Resolve(application, "AccentBrush", ThemeVariant.Dark));
        });

        Assert.Equal(Color.Parse("#047857"), values.Item1);
        Assert.Equal(Color.Parse("#6FC7A6"), values.Item2);
    }

    [Fact]
    public void System_resolves_to_dark_when_the_platform_cannot_report_a_variant()
    {
        Assert.Equal(ThemeVariant.Dark, CoreApplication.ResolveVariant(ThemePreference.System, null));
        Assert.Equal(ThemeVariant.Light, CoreApplication.ResolveVariant(ThemePreference.Light, null));
        Assert.Equal(ThemeVariant.Dark, CoreApplication.ResolveVariant(ThemePreference.Dark, null));
        Assert.Equal(ThemeVariant.Default, CoreApplication.ResolveVariant(ThemePreference.System, PlatformThemeVariant.Light));
    }

    [Fact]
    public async Task A_palette_accent_can_be_applied()
    {
        var values = await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();
            application.ApplyAccent("AccentBlue");

            return (
                Resolve(application, "PrimaryBrush", ThemeVariant.Light),
                Resolve(application, "PrimaryBrush", ThemeVariant.Dark));
        });

        Assert.Equal(Color.Parse("#1B5E9E"), values.Item1);
        Assert.Equal(Color.Parse("#76B4EE"), values.Item2);
    }

    [Fact]
    public async Task An_unknown_accent_is_rejected()
    {
        await Headless.Dispatch(() =>
        {
            var application = new TestApplication();
            application.Initialize();

            Assert.Throws<ArgumentException>(() => application.ApplyAccent(string.Empty));
            Assert.Throws<ArgumentException>(() => application.ApplyAccent("AccentNope"));
        });
    }

    [Fact]
    public async Task Theme_overrides_replace_the_typography_tokens()
    {
        var (font, mono, size) = await Headless.Dispatch(() =>
        {
            var application = new OverridingApplication();
            application.OnFrameworkInitializationCompleted();

            return (
                application.Resources["FontFamily"],
                application.Resources["MonospaceFont"],
                application.Resources["FontSize"]);
        });

        Assert.Equal("Overridden UI", Assert.IsType<FontFamily>(font).Name);
        Assert.Equal("Overridden Mono", Assert.IsType<FontFamily>(mono).Name);
        Assert.Equal(15.0, size);
    }

    private static Color Resolve(Application application, string key, ThemeVariant variant)
    {
        if (application.TryFindResource(key, variant, out var value) && value is ISolidColorBrush brush)
        {
            return brush.Color;
        }

        throw new KeyNotFoundException(key);
    }

    private static double ContrastRatio(Color first, Color second)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        static double Luminance(Color color) =>
            (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        var firstLuminance = Luminance(first);
        var secondLuminance = Luminance(second);

        return (Math.Max(firstLuminance, secondLuminance) + 0.05)
            / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private sealed class TestApplication : CoreApplication
    {
        protected override string ApplicationId => "core-test";
    }

    private sealed class OverridingApplication : CoreApplication
    {
        protected override string ApplicationId => "core-overriding";

        protected override ThemeOptions? ThemeOverrides => new()
        {
            UiFont = new FontFamily("Overridden UI"),
            MonospaceFont = new FontFamily("Overridden Mono"),
            BaseFontSize = 15,
        };
    }
}
