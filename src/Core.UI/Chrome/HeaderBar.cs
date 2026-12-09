// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Core.UI.Adwaita;

namespace Core.UI.Chrome;

public class HeaderBar : Border
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<HeaderBar, string?>(nameof(Title));

    public static readonly StyledProperty<string?> SubtitleProperty =
        AvaloniaProperty.Register<HeaderBar, string?>(nameof(Subtitle));

    public static readonly StyledProperty<Control?> StartContentProperty =
        AvaloniaProperty.Register<HeaderBar, Control?>(nameof(StartContent));

    public static readonly StyledProperty<Control?> CenterContentProperty =
        AvaloniaProperty.Register<HeaderBar, Control?>(nameof(CenterContent));

    public static readonly StyledProperty<Control?> EndContentProperty =
        AvaloniaProperty.Register<HeaderBar, Control?>(nameof(EndContent));

    public static readonly StyledProperty<bool> IsDirtyProperty =
        AvaloniaProperty.Register<HeaderBar, bool>(nameof(IsDirty));

    public static readonly StyledProperty<IImage?> IconProperty =
        AvaloniaProperty.Register<HeaderBar, IImage?>(nameof(Icon));

    private readonly StackPanel _start = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = GnomeMetrics.HeaderBarSpacing,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly StackPanel _end = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = GnomeMetrics.HeaderBarSpacing,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly StackPanel _center = new()
    {
        Orientation = Orientation.Vertical,
        Spacing = 0,
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly Image _icon = new()
    {
        Width = 20,
        Height = 20,
        Margin = new Thickness(0, 0, 8, 0),
        IsVisible = false,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private const double DirtyDotDiameter = 8;
    private const double DirtyDotGap = 6;
    private const double DirtySlotWidth = DirtyDotDiameter + DirtyDotGap;

    private readonly Border _dirtyDot = new()
    {
        Width = DirtyDotDiameter,
        Height = DirtyDotDiameter,
        CornerRadius = new CornerRadius(DirtyDotDiameter / 2),
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
        IsVisible = false,
    };

    private readonly Panel _dirtySlot = new()
    {
        Width = DirtySlotWidth,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly Panel _dirtyBalance = new()
    {
        Width = DirtySlotWidth,
        IsHitTestVisible = false,
    };

    private readonly StackPanel _titles = new()
    {
        Orientation = Orientation.Vertical,
        Spacing = 0,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly StackPanel _identity = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 0,
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    private readonly TextBlock _title = new()
    {
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Classes = { "heading" },
    };

    private readonly TextBlock _subtitle = new()
    {
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        IsVisible = false,
        Classes = { "subtitle" },
    };

    private readonly ContentPresenter _centerContent = new()
    {
        HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
        IsVisible = false,
    };

    public HeaderBar()
    {
        MinHeight = GnomeMetrics.HeaderBarHeight;
        Padding = new Thickness(GnomeMetrics.HeaderBarHorizontalPadding, 0);
        Background = ThemeBrushes.Resolve("SurfaceBrush");
        BorderBrush = ThemeBrushes.Resolve("BorderBrush");
        BorderThickness = new Thickness(0, 0, 0, 1);

        _dirtySlot.Children.Add(_dirtyDot);
        ThemeResources.Bind(_dirtyDot, Border.BackgroundProperty, "PrimaryBrush");
        ToolTip.SetTip(_dirtyDot, "Unsaved changes");

        _titles.Children.Add(_title);
        _titles.Children.Add(_subtitle);
        _identity.Children.Add(_icon);
        _identity.Children.Add(_dirtySlot);
        _identity.Children.Add(_titles);
        _identity.Children.Add(_dirtyBalance);
        _center.Children.Add(_identity);
        _center.Children.Add(_centerContent);

        _start.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left;
        _end.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Right;
        _center.HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center;

        var grid = new Grid();

        grid.Children.Add(_start);
        grid.Children.Add(_center);
        grid.Children.Add(_end);

        Child = grid;
    }

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public Control? StartContent
    {
        get => GetValue(StartContentProperty);
        set => SetValue(StartContentProperty, value);
    }

    public Control? CenterContent
    {
        get => GetValue(CenterContentProperty);
        set => SetValue(CenterContentProperty, value);
    }

    public Control? EndContent
    {
        get => GetValue(EndContentProperty);
        set => SetValue(EndContentProperty, value);
    }

    public bool IsDirty
    {
        get => GetValue(IsDirtyProperty);
        set => SetValue(IsDirtyProperty, value);
    }

    public IImage? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TitleProperty)
        {
            _title.Text = Title;
            UpdateDirtyMarker();
        }
        else if (change.Property == IsDirtyProperty)
        {
            UpdateDirtyMarker();
        }
        else if (change.Property == SubtitleProperty)
        {
            _subtitle.Text = Subtitle;
            _subtitle.IsVisible = !string.IsNullOrEmpty(Subtitle);
        }
        else if (change.Property == CenterContentProperty)
        {
            var hasCenter = CenterContent is not null;
            _centerContent.Content = CenterContent;
            _centerContent.IsVisible = hasCenter;
            _identity.IsVisible = !hasCenter;
        }
        else if (change.Property == IconProperty)
        {
            _icon.Source = Icon;
            _icon.IsVisible = Icon is not null;
        }
        else if (change.Property == StartContentProperty)
        {
            SetSlot(_start, StartContent);
        }
        else if (change.Property == EndContentProperty)
        {
            SetSlot(_end, EndContent);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (IsPointerOnInteractiveChild(e)) { return; }

        if (e.ClickCount == 2)
        {
            if (TopLevel.GetTopLevel(this) is Window window && window.CanMaximize)
            {
                window.WindowState = window.WindowState == WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
            }

            return;
        }

        (TopLevel.GetTopLevel(this) as Window)?.BeginMoveDrag(e);
    }

    internal static bool IsInteractive(Visual? source)
    {
        for (var current = source; current is not null && current is not HeaderBar; current = current.GetVisualParent())
        {
            if (current is Control { Focusable: true } or Button or ToggleButton or MenuItem)
            {
                return true;
            }
        }

        return false;
    }

    internal bool IsPointerOnInteractiveChild(PointerPressedEventArgs e)
    {
        var hit = this.GetVisualsAt(e.GetPosition(this)).FirstOrDefault();

        return IsInteractive(e.Source as Visual) || IsInteractive(hit);
    }

    private static void SetSlot(Panel slot, Control? content)
    {
        slot.Children.Clear();

        if (content is not null)
        {
            slot.Children.Add(content);
        }
    }

    private void UpdateDirtyMarker()
    {
        _dirtyDot.IsVisible = IsDirty;

        if (!IsDirty)
        {
            _title.ClearValue(AutomationProperties.NameProperty);
            return;
        }

        AutomationProperties.SetName(
            _title,
            string.IsNullOrEmpty(Title) ? "Unsaved changes" : $"{Title}, unsaved changes");
    }

    internal void ApplyTheme()
    {
        Background = ThemeBrushes.Resolve("SurfaceBrush");
        BorderBrush = ThemeBrushes.Resolve("BorderBrush");
    }
}
