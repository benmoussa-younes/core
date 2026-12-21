// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Core.UI.Adwaita;
using Core.UI.Hosting;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class VerdantThemeTests
{
    private static readonly string[] SemanticTokens =
    [
        "PageBrush", "CardBrush", "RaisedBrush", "OverlayBrush", "InkBrush", "InkMutedBrush",
        "InkDisabledBrush", "RuleBrush", "RuleStrongBrush", "AccentBrush", "AccentStrongBrush",
        "AccentWashBrush", "OnAccentBrush", "FocusBrush", "HoverBrush", "SelectionBrush",
        "WarnBrush", "WarnWashBrush", "DangerBrush", "DangerWashBrush", "OnDangerBrush",
        "SuccessBrush", "SuccessWashBrush", "CodeBgBrush", "CodeInkBrush", "CodeAccentBrush",
        "InlineBgBrush", "ScrimBrush", "ScrimForegroundBrush", "ShadowBrush",
    ];

    private static readonly string[] LegacyTokens =
    [
        "BackgroundBrush", "SurfaceBrush", "SurfaceRaisedBrush", "ForegroundBrush",
        "MutedForegroundBrush", "BorderBrush", "ViewBrush", "GridHeaderBrush", "RowNumberBrush",
        "GridLineBrush", "PrimaryBrush", "PrimaryForegroundBrush", "AccentTextBrush",
        "HighlightBrush", "SelectedBrush", "ErrorBrush", "DestructiveBrush", "WarningBrush",
    ];

    [Fact]
    public async Task Both_variants_define_every_semantic_and_legacy_token()
    {
        var missing = await Headless.Dispatch(() =>
        {
            var failures = new List<string>();
            var application = Application.Current!;

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                foreach (var key in SemanticTokens.Concat(LegacyTokens))
                {
                    if (!application.TryFindResource(key, variant, out var value) || value is not ISolidColorBrush)
                    {
                        failures.Add($"{variant}:{key}");
                    }
                }
            }

            return failures;
        });

        Assert.Empty(missing);
    }

    [Fact]
    public async Task The_light_and_dark_surfaces_are_the_verdant_tokens()
    {
        var colours = await Headless.Dispatch(() => new
        {
            LightPage = Resolve("PageBrush", ThemeVariant.Light),
            LightCard = Resolve("CardBrush", ThemeVariant.Light),
            LightInk = Resolve("InkBrush", ThemeVariant.Light),
            LightAccent = Resolve("AccentBrush", ThemeVariant.Light),
            LightSelection = Resolve("SelectionBrush", ThemeVariant.Light),
            DarkPage = Resolve("PageBrush", ThemeVariant.Dark),
            DarkCard = Resolve("CardBrush", ThemeVariant.Dark),
            DarkInk = Resolve("InkBrush", ThemeVariant.Dark),
            DarkAccent = Resolve("AccentBrush", ThemeVariant.Dark),
            DarkSelection = Resolve("SelectionBrush", ThemeVariant.Dark),
        });

        Assert.Equal(Color.Parse("#F7F8F6"), colours.LightPage);
        Assert.Equal(Color.Parse("#FBFCFA"), colours.LightCard);
        Assert.Equal(Color.Parse("#14201C"), colours.LightInk);
        Assert.Equal(Color.Parse("#047857"), colours.LightAccent);
        Assert.Equal(Color.Parse("#C5DFD6"), colours.LightSelection);
        Assert.Equal(Color.Parse("#1A2622"), colours.DarkPage);
        Assert.Equal(Color.Parse("#22302B"), colours.DarkCard);
        Assert.Equal(Color.Parse("#DCE8E2"), colours.DarkInk);
        Assert.Equal(Color.Parse("#6FC7A6"), colours.DarkAccent);
        Assert.Equal(Color.Parse("#2B5948"), colours.DarkSelection);
    }

    [Fact]
    public async Task Every_catalog_accent_keeps_the_theme_text_pairs_readable_in_both_variants()
    {
        var failures = await Headless.Dispatch(() =>
        {
            var application = Assert.IsAssignableFrom<CoreApplication>(Application.Current);
            var problems = new List<string>();

            foreach (var entry in AccentPalette.Catalog)
            {
                application.ApplyAccent(entry.Key);
                foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
                {
                    var pairs = new (string Name, string Foreground, string Background)[]
                    {
                        ("accent-on-page", "AccentBrush", "PageBrush"),
                        ("accent-on-card", "AccentBrush", "CardBrush"),
                        ("strong-on-page", "AccentStrongBrush", "PageBrush"),
                        ("text-on-page", "AccentTextBrush", "PageBrush"),
                        ("text-on-card", "AccentTextBrush", "CardBrush"),
                        ("on-accent-on-accent", "OnAccentBrush", "AccentBrush"),
                        ("primary-foreground-on-primary", "PrimaryForegroundBrush", "PrimaryBrush"),
                        ("ink-on-selection", "InkBrush", "SelectionBrush"),
                        ("ink-on-hover", "InkBrush", "HoverBrush"),
                        ("ink-on-wash", "InkBrush", "AccentWashBrush"),
                    };

                    foreach (var (name, foreground, background) in pairs)
                    {
                        var ratio = Contrast(Resolve(foreground, variant), Resolve(background, variant));
                        if (ratio < 4.5)
                        {
                            problems.Add($"{entry.Key}:{variant}:{name}={ratio:F2}");
                        }
                    }
                }
            }

            application.ApplyAccent("AccentEmerald");
            return problems;
        });

        Assert.Empty(failures);
    }

    [Fact]
    public async Task The_emerald_derivation_matches_the_default_token_values()
    {
        var differences = await Headless.Dispatch(() =>
        {
            var application = Assert.IsAssignableFrom<CoreApplication>(Application.Current);
            application.ApplyAccent("AccentEmerald");
            string[] keys =
            [
                "AccentBrush", "AccentStrongBrush", "AccentWashBrush", "OnAccentBrush",
                "FocusBrush", "HoverBrush", "SelectionBrush", "PrimaryBrush",
                "PrimaryForegroundBrush", "AccentTextBrush", "HighlightBrush", "SelectedBrush",
                "CodeAccentBrush", "DatePickerButtonBackground",
                "DatePickerButtonBackgroundPointerOver", "DatePickerButtonBackgroundPressed",
                "DatePickerFlyoutPresenterHighlightFill", "TimePickerButtonBackground",
                "TimePickerButtonBackgroundPointerOver", "TimePickerButtonBackgroundPressed",
                "TimePickerFlyoutPresenterHighlightFill", "ScrollBarTrackFillPointerOver",
                "ScrollBarButtonBackgroundPointerOver", "ScrollBarButtonBackgroundPressed",
            ];
            var expectedLight = new Dictionary<string, Color>
            {
                ["AccentBrush"] = Color.Parse("#047857"),
                ["AccentStrongBrush"] = Color.Parse("#065F46"),
                ["AccentWashBrush"] = Color.Parse("#ECF4F0"),
                ["OnAccentBrush"] = Color.Parse("#FFFFFF"),
                ["FocusBrush"] = Color.Parse("#047857"),
                ["HoverBrush"] = Color.Parse("#E1EEE9"),
                ["SelectionBrush"] = Color.Parse("#C5DFD6"),
                ["PrimaryBrush"] = Color.Parse("#047857"),
                ["PrimaryForegroundBrush"] = Color.Parse("#FFFFFF"),
                ["AccentTextBrush"] = Color.Parse("#065F46"),
                ["HighlightBrush"] = Color.Parse("#ECF4F0"),
                ["SelectedBrush"] = Color.Parse("#C5DFD6"),
                ["CodeAccentBrush"] = Color.Parse("#6FC7A6"),
                ["DatePickerButtonBackground"] = Color.Parse("#ECF4F0"),
                ["DatePickerButtonBackgroundPointerOver"] = Color.Parse("#E1EEE9"),
                ["DatePickerButtonBackgroundPressed"] = Color.Parse("#C5DFD6"),
                ["DatePickerFlyoutPresenterHighlightFill"] = Color.Parse("#C5DFD6"),
                ["TimePickerButtonBackground"] = Color.Parse("#ECF4F0"),
                ["TimePickerButtonBackgroundPointerOver"] = Color.Parse("#E1EEE9"),
                ["TimePickerButtonBackgroundPressed"] = Color.Parse("#C5DFD6"),
                ["TimePickerFlyoutPresenterHighlightFill"] = Color.Parse("#C5DFD6"),
                ["ScrollBarTrackFillPointerOver"] = Color.Parse("#ECF4F0"),
                ["ScrollBarButtonBackgroundPointerOver"] = Color.Parse("#ECF4F0"),
                ["ScrollBarButtonBackgroundPressed"] = Color.Parse("#C5DFD6"),
            };
            var expectedDark = new Dictionary<string, Color>
            {
                ["AccentBrush"] = Color.Parse("#6FC7A6"),
                ["AccentStrongBrush"] = Color.Parse("#8BD6BA"),
                ["AccentWashBrush"] = Color.Parse("#203930"),
                ["OnAccentBrush"] = Color.Parse("#000000"),
                ["FocusBrush"] = Color.Parse("#6FC7A6"),
                ["HoverBrush"] = Color.Parse("#30433C"),
                ["SelectionBrush"] = Color.Parse("#2B5948"),
                ["PrimaryBrush"] = Color.Parse("#6FC7A6"),
                ["PrimaryForegroundBrush"] = Color.Parse("#000000"),
                ["AccentTextBrush"] = Color.Parse("#6FC7A6"),
                ["HighlightBrush"] = Color.Parse("#203930"),
                ["SelectedBrush"] = Color.Parse("#2B5948"),
                ["CodeAccentBrush"] = Color.Parse("#6FC7A6"),
                ["DatePickerButtonBackground"] = Color.Parse("#203930"),
                ["DatePickerButtonBackgroundPointerOver"] = Color.Parse("#30433C"),
                ["DatePickerButtonBackgroundPressed"] = Color.Parse("#2B5948"),
                ["DatePickerFlyoutPresenterHighlightFill"] = Color.Parse("#2B5948"),
                ["TimePickerButtonBackground"] = Color.Parse("#203930"),
                ["TimePickerButtonBackgroundPointerOver"] = Color.Parse("#30433C"),
                ["TimePickerButtonBackgroundPressed"] = Color.Parse("#2B5948"),
                ["TimePickerFlyoutPresenterHighlightFill"] = Color.Parse("#2B5948"),
                ["ScrollBarTrackFillPointerOver"] = Color.Parse("#203930"),
                ["ScrollBarButtonBackgroundPointerOver"] = Color.Parse("#203930"),
                ["ScrollBarButtonBackgroundPressed"] = Color.Parse("#2B5948"),
            };
            var problems = new List<string>();

            foreach (var key in keys)
            {
                if (Resolve(key, ThemeVariant.Light) != expectedLight[key])
                {
                    problems.Add($"light:{key}={Resolve(key, ThemeVariant.Light)}");
                }

                if (Resolve(key, ThemeVariant.Dark) != expectedDark[key])
                {
                    problems.Add($"dark:{key}={Resolve(key, ThemeVariant.Dark)}");
                }
            }

            return problems;
        });

        Assert.Empty(differences);
    }

    [Fact]
    public async Task The_text_and_action_pairs_meet_wcag_aa_contrast()
    {
        var ratios = await Headless.Dispatch(() =>
        {
            var failures = new List<string>();

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                var pairs = new (string Name, string Foreground, string Background)[]
                {
                    ("ink-on-page", "InkBrush", "PageBrush"),
                    ("muted-on-page", "InkMutedBrush", "PageBrush"),
                    ("accent-on-page", "AccentBrush", "PageBrush"),
                    ("accent-on-card", "AccentBrush", "CardBrush"),
                    ("on-accent-on-accent", "OnAccentBrush", "AccentBrush"),
                    ("on-danger-on-danger", "OnDangerBrush", "DangerBrush"),
                    ("warn-on-warn-wash", "WarnBrush", "WarnWashBrush"),
                    ("danger-on-danger-wash", "DangerBrush", "DangerWashBrush"),
                    ("ink-on-selection", "InkBrush", "SelectionBrush"),
                };

                foreach (var (name, foreground, background) in pairs)
                {
                    var ratio = Contrast(Resolve(foreground, variant), Resolve(background, variant));
                    if (ratio < 4.5)
                    {
                        failures.Add($"{variant}:{name}={ratio:F2}");
                    }
                }
            }

            return failures;
        });

        Assert.Empty(ratios);
    }

    [Fact]
    public async Task The_scroll_bar_tokens_are_present_in_both_variants()
    {
        var missing = await Headless.Dispatch(() =>
        {
            string[] keys =
            [
                "ScrollBarBackground", "ScrollBarThumbFillPointerOver", "ScrollBarThumbFillPressed",
                "ScrollBarThumbFillDisabled", "ScrollBarTrackFill", "ScrollBarTrackStroke",
                "ScrollBarForeground", "ScrollBarButtonArrowForeground",
            ];
            var failures = new List<string>();
            var application = Application.Current!;

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                foreach (var key in keys)
                {
                    if (!application.TryFindResource(key, variant, out var value) || value is not ISolidColorBrush)
                    {
                        failures.Add($"{variant}:{key}");
                    }
                }

                if (!application.TryFindResource("ScrollBarThumbBackgroundColor", variant, out var colour) || colour is not Color)
                {
                    failures.Add($"{variant}:ScrollBarThumbBackgroundColor");
                }
            }

            return failures;
        });

        Assert.Empty(missing);
    }

    [Fact]
    public async Task An_application_without_theme_includes_gets_the_shared_theme_by_default()
    {
        var (page, icon, hasStyles) = await Headless.Dispatch(() =>
        {
            var application = new BareApplication();
            application.Initialize();
            application.OnFrameworkInitializationCompleted();
            var found = application.TryFindResource("PageBrush", ThemeVariant.Dark, out var value) && value is ISolidColorBrush;
            var iconFound = application.TryFindResource("IconSave", ThemeVariant.Dark, out _);
            var styled = application.Styles.OfType<Core.UI.Themes.VerdantStyles>().Any();
            return (found ? ((ISolidColorBrush)value!).Color : default, iconFound, styled);
        });

        Assert.Equal(Color.Parse("#1A2622"), page);
        Assert.True(icon);
        Assert.True(hasStyles);
    }

    [Fact]
    public async Task The_typography_tokens_use_inter_and_the_desktop_scale()
    {
        var values = await Headless.Dispatch(() => new
        {
            Family = ThemeResources.ResolveFontFamily("FontFamily"),
            Mono = ThemeResources.ResolveFontFamily("MonospaceFont"),
            Caption = ThemeResources.ResolveDouble("FontSizeCaption"),
            Small = ThemeResources.ResolveDouble("FontSizeSmall"),
            Body = ThemeResources.ResolveDouble("FontSize"),
            Section = ThemeResources.ResolveDouble("FontSizeSection"),
            Title = ThemeResources.ResolveDouble("FontSizeTitle"),
            Display = ThemeResources.ResolveDouble("FontSizeDisplay"),
        });

        Assert.StartsWith("Inter", values.Family.Name, StringComparison.Ordinal);
        Assert.StartsWith("Cascadia Code", values.Mono.Name, StringComparison.Ordinal);
        Assert.Equal(12.0, values.Caption);
        Assert.Equal(13.0, values.Small);
        Assert.Equal(14.0, values.Body);
        Assert.Equal(16.0, values.Section);
        Assert.Equal(20.0, values.Title);
        Assert.Equal(28.0, values.Display);
    }

    private static Color Resolve(string key, ThemeVariant variant)
    {
        var application = Application.Current!;

        if (application.TryFindResource(key, variant, out var value) && value is ISolidColorBrush brush)
        {
            return brush.Color;
        }

        throw new KeyNotFoundException(key);
    }

    private sealed class BareApplication : Core.UI.Hosting.CoreApplication
    {
        protected override string ApplicationId => "core-bare";
    }

    private static double Contrast(Color first, Color second)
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
}
