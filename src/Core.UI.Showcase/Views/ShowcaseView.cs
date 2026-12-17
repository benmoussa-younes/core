// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Core.Mvp.Services;
using Core.Mvp.Views;
using Core.Results;
using Core.UI.Adwaita;
using Core.UI.Chrome;
using Core.UI.Controls;

namespace Core.UI.Showcase.Views;

public partial class ShowcaseView : UserControl, IView
{
    private readonly TextBlock _lightState;
    private readonly TextBlock _darkState;
    private readonly TextBlock _dialogResult;

    public ShowcaseView()
    {
        InitializeComponent();

        _lightState = this.FindControl<TextBlock>("LightStateText")!;
        _darkState = this.FindControl<TextBlock>("DarkStateText")!;
        _dialogResult = this.FindControl<TextBlock>("DialogResultText")!;

        var autoComplete = this.FindControl<AutoCompleteBox>("AutoCompleteSample")!;
        autoComplete.ItemsSource = new[] { "Automatic", "Light", "Dark", "System" };

        this.FindControl<Image>("BrandImage")!.Source = new DrawingImage(new GeometryDrawing
        {
            Brush = ThemeResources.ResolveBrush("AccentBrush"),
            Geometry = StreamGeometry.Parse("M4 3 H20 L21 4 V20 L20 21 H4 L3 20 V4 Z M8 8 H16 V16 H8 Z"),
        });

        PopulateSurfaces();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public void SetTheme(ThemeVariant variant)
    {
        _lightState.Text = variant == ThemeVariant.Light ? "active" : variant == ThemeVariant.Default ? "system" : string.Empty;
        _darkState.Text = variant == ThemeVariant.Dark ? "active" : variant == ThemeVariant.Default ? "system" : string.Empty;
    }

    public void SetBusy(bool busy)
    {
    }

    public void ShowError(CoreError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (TopLevel.GetTopLevel(this) is CoreWindow window)
        {
            window.Notifications.Toast(error.Message, MessageSeverity.Error);
        }
    }

    private CoreWindow? Window => TopLevel.GetTopLevel(this) as CoreWindow;

    private void OnInfoToast(object? sender, RoutedEventArgs e) =>
        Window?.Notifications.Toast("Informational message.", MessageSeverity.Information);

    private void OnSuccessToast(object? sender, RoutedEventArgs e) =>
        Window?.Notifications.Toast("Operation completed.", MessageSeverity.Success);

    private void OnWarningToast(object? sender, RoutedEventArgs e) =>
        Window?.Notifications.Toast("Something needs attention.", MessageSeverity.Warning);

    private void OnErrorToast(object? sender, RoutedEventArgs e) =>
        Window?.Notifications.Toast("Something failed.", MessageSeverity.Error);

    private void OnBanner(object? sender, RoutedEventArgs e) =>
        Window?.Notifications.Banner("A persistent banner stays until it is dismissed.", MessageSeverity.Error);

    private async void OnConfirm(object? sender, RoutedEventArgs e)
    {
        if (Window is not { } window)
        {
            return;
        }

        var result = await window.Dialogs.ConfirmAsync(new ConfirmRequest(
            "Confirm action",
            "The shared confirm dialog uses the scrim, surface and button tokens.",
            "Apply",
            CancelLabel: "Cancel"));
        _dialogResult.Text = $"Confirm result: {result}";
    }

    private async void OnDestructiveConfirm(object? sender, RoutedEventArgs e)
    {
        if (Window is not { } window)
        {
            return;
        }

        var result = await window.Dialogs.ConfirmAsync(new ConfirmRequest(
            "Delete item",
            "This destructive confirm shows the danger action.",
            "Delete",
            CancelLabel: "Keep",
            Destructive: true));
        _dialogResult.Text = $"Destructive result: {result}";
    }

    private async void OnPrompt(object? sender, RoutedEventArgs e)
    {
        if (Window is not { } window)
        {
            return;
        }

        var value = await window.Prompts.PromptAsync(new PromptRequest(
            "Rename item",
            "New name",
            "Draft"));
        _dialogResult.Text = value is null ? "Prompt cancelled." : $"Prompt value: {value}";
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
