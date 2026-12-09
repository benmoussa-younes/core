// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Core.Mvp.Presentation;
using Core.UI.Adwaita;

namespace Core.UI.Chrome;

internal class ActionBar : StackPanel
{
    public static readonly StyledProperty<CommandSet?> CommandsProperty =
        AvaloniaProperty.Register<ActionBar, CommandSet?>(nameof(Commands));

    private IReadOnlyList<AppCommand>? _rendered;

    public ActionBar()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 2;
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center;
    }

    public event Action<string>? CommandInvoked;

    public CommandSet? Commands
    {
        get => GetValue(CommandsProperty);
        set => SetValue(CommandsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == CommandsProperty)
        {
            Rebuild();
        }
    }

    internal void Rebuild(bool force = false)
    {
        if (Commands is not { } set)
        {
            _rendered = null;
            Children.Clear();
            return;
        }

        if (!force && SameCommands(_rendered, set.Commands))
        {
            return;
        }

        _rendered = set.Commands;
        Children.Clear();

        string? group = null;

        foreach (var command in set.Commands)
        {
            if (group is not null && !string.Equals(group, command.Group, StringComparison.Ordinal))
            {
                Children.Add(new Border
                {
                    Width = 1,
                    Margin = new Thickness(4, 6),
                    Background = ThemeBrushes.Resolve("BorderBrush"),
                });
            }

            group = command.Group;
            Children.Add(CreateButton(command));
        }
    }

    private Button CreateButton(AppCommand command)
    {
        var button = new Button { IsEnabled = command.IsEnabled };

        button.Classes.Add("tool");

        if (command.IsChecked)
        {
            button.Classes.Add("active");
        }

        if (command.IconKey is { } iconKey && ThemeIcons.Resolve(iconKey) is { } geometry)
        {
            var glyph = new global::Avalonia.Controls.Shapes.Path { Data = geometry };
            glyph.Classes.Add("icon");
            button.Content = glyph;
        }
        else
        {
            button.Content = command.Label;
            button.Classes.Add("text");
        }

        var tip = command.ToolTip ?? command.Label;

        if (!string.IsNullOrEmpty(command.Shortcut))
        {
            tip = $"{tip} ({command.Shortcut})";
        }

        ToolTip.SetTip(button, tip);
        AutomationProperties.SetName(button, tip);
        button.Click += (_, _) => CommandInvoked?.Invoke(command.Id);

        return button;
    }

    internal static bool SameCommands(IReadOnlyList<AppCommand>? left, IReadOnlyList<AppCommand>? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (var index = 0; index < left.Count; index++)
        {
            if (!EqualityComparer<AppCommand>.Default.Equals(left[index], right[index]))
            {
                return false;
            }
        }

        return true;
    }
}
