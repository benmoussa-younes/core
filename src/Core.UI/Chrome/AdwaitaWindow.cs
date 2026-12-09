// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Core.UI.Adwaita;
using Core.UI.Hosting;

namespace Core.UI.Chrome;

public class AdwaitaWindow : Window
{
    public static readonly StyledProperty<bool> ClientSideDecorationsProperty =
        AvaloniaProperty.Register<AdwaitaWindow, bool>(nameof(ClientSideDecorations), defaultValue: true);

    private readonly GraphicsBackend _backend;

    public AdwaitaWindow()
    {
        _backend = PlatformSelection.FromEnvironment();
        Background = ThemeBrushes.Resolve("BackgroundBrush");
        ApplyDecorations(ClientDecorationSelection.FromEnvironment(ClientSideDecorations, _backend));
        ActualThemeVariantChanged += (_, _) => Background = ThemeBrushes.Resolve("BackgroundBrush");
    }

    public bool ClientSideDecorations
    {
        get => GetValue(ClientSideDecorationsProperty);
        set => SetValue(ClientSideDecorationsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ClientSideDecorationsProperty)
        {
            ApplyDecorations(ClientDecorationSelection.FromEnvironment(ClientSideDecorations, _backend));
        }
    }

    internal void ApplyDecorations(bool useClientSideDecorations)
    {
        if (useClientSideDecorations)
        {
            WindowDecorations = global::Avalonia.Controls.WindowDecorations.None;
            ExtendClientAreaToDecorationsHint = true;
        }
        else
        {
            WindowDecorations = global::Avalonia.Controls.WindowDecorations.Full;
            ExtendClientAreaToDecorationsHint = false;
        }
    }
}
