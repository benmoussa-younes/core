// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Core.UI.Adwaita;
using Core.Mvp.Services;

namespace Core.UI.Controls;

public sealed class StatusChip : UserControl
{
    private readonly Border _chip;
    private readonly Ellipse _dot;
    private readonly TextBlock _text;

    public StatusChip()
    {
        _dot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center };
        _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };

        _chip = new Border
        {
            CornerRadius = new CornerRadius(9999),
            Padding = new Thickness(8, 3),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { _dot, _text },
            },
        };

        Content = _chip;

        Clear();
    }

    public string State { get; private set; } = string.Empty;

    internal Ellipse Dot => _dot;

    internal Border Chip => _chip;

    public void Show(string state, MessageSeverity severity)
    {
        ArgumentNullException.ThrowIfNull(state);

        State = state;
        _text.Text = state;

        var tone = severity switch
        {
            MessageSeverity.Success => "SuccessBrush",
            MessageSeverity.Warning => "WarningBrush",
            MessageSeverity.Error => "ErrorBrush",
            _ => "MutedForegroundBrush",
        };
        var wash = severity switch
        {
            MessageSeverity.Success => "SuccessWashBrush",
            MessageSeverity.Warning => "WarnWashBrush",
            MessageSeverity.Error => "DangerWashBrush",
            _ => "InlineBgBrush",
        };
        ThemeResources.Bind(_dot, Shape.FillProperty, tone);
        ThemeResources.Bind(_text, TextBlock.ForegroundProperty, tone);
        ThemeResources.Bind(_chip, Border.BackgroundProperty, wash);

        IsVisible = state.Length > 0;
    }

    public void Clear()
    {
        State = string.Empty;
        _text.Text = string.Empty;
        IsVisible = false;
    }
}
