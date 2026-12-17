// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Core.UI.Adwaita;
using Core.UI.Chrome;

namespace Core.UI.Dialogs;

public class CoreDialog : AdwaitaWindow
{
    private readonly ContentPresenter _body = new();
    private readonly WindowControls _controls = new();

    public CoreDialog()
    {
        WindowDecorations = global::Avalonia.Controls.WindowDecorations.None;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = GnomeMetrics.HeaderBarHeight;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        CanResize = false;
        CanMinimize = false;
        CanMaximize = false;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Width = 600;

        _controls.IsMinimizeVisible = false;
        _controls.IsMaximizeVisible = false;
        _controls.CloseRequested += (_, _) => Close();

        Header = new HeaderBar { EndContent = _controls };

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(Header, 0);
        Grid.SetRow(_body, 1);
        grid.Children.Add(Header);
        grid.Children.Add(_body);

        var frame = new Border { BorderThickness = new Thickness(1), ClipToBounds = true, Child = grid };
        ThemeResources.Bind(frame, Border.BorderBrushProperty, "BorderBrush");
        ThemeResources.Bind(frame, Border.BackgroundProperty, "BackgroundBrush");
        ThemeResources.Bind(frame, Border.CornerRadiusProperty, "WindowCornerRadius");
        Content = frame;

        ActualThemeVariantChanged += (_, _) =>
        {
            Background = Brushes.Transparent;
            Header.ApplyTheme();
            _controls.ApplyTheme();
        };
    }

    public HeaderBar Header { get; }

    public Control? DialogContent
    {
        get => _body.Content as Control;
        set => _body.Content = value;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TitleProperty)
        {
            Header.Title = Title;
        }
    }
}
