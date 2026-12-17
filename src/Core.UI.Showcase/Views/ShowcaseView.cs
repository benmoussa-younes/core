// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Core.Mvp.Services;
using Core.UI.Controls;

namespace Core.UI.Showcase.Views;

public partial class ShowcaseView : UserControl
{
    private readonly RadioButton _system;
    private readonly RadioButton _light;
    private readonly RadioButton _dark;
    private readonly TextBlock _state;
    private bool _syncing;

    public ShowcaseView()
    {
        InitializeComponent();

        _system = this.FindControl<RadioButton>("SystemRadio")!;
        _light = this.FindControl<RadioButton>("LightRadio")!;
        _dark = this.FindControl<RadioButton>("DarkRadio")!;
        _state = this.FindControl<TextBlock>("ThemeStateText")!;

        _system.IsCheckedChanged += (_, _) => Select(ThemePreference.System);
        _light.IsCheckedChanged += (_, _) => Select(ThemePreference.Light);
        _dark.IsCheckedChanged += (_, _) => Select(ThemePreference.Dark);

        Sync(Application.Current?.RequestedThemeVariant ?? ThemeVariant.Default);
        PopulateSurfaces();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void Select(ThemePreference preference)
    {
        if (_syncing || Application.Current is not { } application || !IsSelected(preference))
        {
            return;
        }

        application.RequestedThemeVariant = preference switch
        {
            ThemePreference.Light => ThemeVariant.Light,
            ThemePreference.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
        Sync(application.RequestedThemeVariant);
    }

    private bool IsSelected(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => _light.IsChecked == true,
        ThemePreference.Dark => _dark.IsChecked == true,
        _ => _system.IsChecked == true,
    };

    private void Sync(ThemeVariant requested)
    {
        _syncing = true;
        _system.IsChecked = requested == ThemeVariant.Default;
        _light.IsChecked = requested == ThemeVariant.Light;
        _dark.IsChecked = requested == ThemeVariant.Dark;
        _state.Text = requested == ThemeVariant.Default ? "Theme: System"
            : requested == ThemeVariant.Light ? "Theme: Light"
            : "Theme: Dark";
        _syncing = false;
    }

    private void PopulateSurfaces()
    {
        var examples = this.FindControl<StackPanel>("SurfaceExamples")!;

        examples.Children.Add(new Card(
            "Card",
            new TextBlock
            {
                Text = "A shared card on the page surface with a rule border and the surface radius.",
                TextWrapping = TextWrapping.Wrap,
            },
            new Button { Content = "Primary action", Classes = { "primary" }, HorizontalAlignment = HorizontalAlignment.Left }));

        examples.Children.Add(new FieldRow("Field label", new TextBox { PlaceholderText = "Value" }));

        var empty = new EmptyState();
        empty.Configure("Nothing selected", "The shared empty state names the next action.", "Create");
        examples.Children.Add(empty);

        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        foreach (var (label, severity) in new[]
                 {
                     ("Success", MessageSeverity.Success),
                     ("Warning", MessageSeverity.Warning),
                     ("Error", MessageSeverity.Error),
                     ("Neutral", MessageSeverity.Information),
                 })
        {
            var chip = new StatusChip();
            chip.Show(label, severity);
            chips.Children.Add(chip);
        }

        examples.Children.Add(new Card("Status", chips));
    }
}
