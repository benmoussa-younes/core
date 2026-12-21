// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.UI.Chrome;
using Core.UI.Hosting;

namespace Core.UI.Tray;

public sealed class TrayService : ITrayService, IDisposable
{
    private readonly WindowIcon? _icon;
    private readonly Func<bool>? _availabilityProbe;
    private readonly Action? _defaultActivated;
    private Action<string> _activated;
    private TrayIcon? _tray;
    private IReadOnlyList<AppCommand>? _rendered;
    private string? _requestedToolTip;
    private CommandSet? _requestedMenu;
    private int _disposed;

    public TrayService(
        WindowIcon? icon,
        Action<string> activated,
        Func<bool>? isAvailable = null,
        Action? defaultActivated = null)
    {
        ArgumentNullException.ThrowIfNull(activated);

        _icon = icon;
        _activated = activated;
        _availabilityProbe = isAvailable;
        _defaultActivated = defaultActivated;
    }

    public bool IsAvailable => _availabilityProbe?.Invoke() ?? true;

    public Action<string> Activated
    {
        get => _activated;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _activated = value;
        }
    }

    public void Show(string toolTip, CommandSet menu)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(toolTip);
        ArgumentNullException.ThrowIfNull(menu);
        UiServices.Dispatcher.VerifyAccess();

        _requestedToolTip = toolTip;
        _requestedMenu = menu;

        if (!IsAvailable)
        {
            return;
        }

        var tray = _tray ??= new TrayIcon();

        tray.Icon = _icon;
        tray.Command = _defaultActivated is null
            ? null
            : new TrayCommand(true, _defaultActivated);

        if (!string.Equals(tray.ToolTipText, toolTip, StringComparison.Ordinal) ||
            !ActionBar.SameCommands(_rendered, menu.Commands))
        {
            tray.Menu = BuildMenu(menu, id => _activated(id));
            _rendered = menu.Commands;
        }

        tray.ToolTipText = toolTip;
        tray.IsVisible = true;

        Register(tray);
    }

    internal NativeMenu? Menu => _tray?.Menu;

    public void Hide()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        UiServices.Dispatcher.VerifyAccess();
        _requestedToolTip = null;
        _requestedMenu = null;

        if (_tray is not null)
        {
            _tray.IsVisible = false;
        }
    }

    internal void Refresh()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        UiServices.Dispatcher.VerifyAccess();

        if (!IsAvailable)
        {
            if (_tray is not null)
            {
                _tray.IsVisible = false;
            }

            return;
        }

        if (_requestedToolTip is { } toolTip && _requestedMenu is { } menu)
        {
            Show(toolTip, menu);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        if (_tray is null)
        {
            return;
        }

        _tray.IsVisible = false;
        Unregister(_tray);
        _tray.Dispose();
        _tray = null;
    }

    internal static NativeMenu BuildMenu(CommandSet menu, Action<string> activated)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(activated);

        var native = new NativeMenu();
        string? group = null;

        foreach (var command in menu.Commands)
        {
            if (group is not null && !string.Equals(group, command.Group, StringComparison.Ordinal))
            {
                native.Items.Add(new NativeMenuItemSeparator());
            }

            group = command.Group;

            var item = new NativeMenuItem
            {
                Header = command.Label,
                IsEnabled = command.IsEnabled,
                IsChecked = command.IsChecked,
            };

            var id = command.Id;
            item.Command = new TrayCommand(command.IsEnabled, () => activated(id));
            native.Items.Add(item);
        }

        return native;
    }

    private static void Register(TrayIcon tray)
    {
        if (Application.Current is { } application)
        {
            var icons = TrayIcon.GetIcons(application);

            if (icons is null)
            {
                TrayIcon.SetIcons(application, new TrayIcons { tray });
            }
            else if (!icons.Contains(tray))
            {
                icons.Add(tray);
            }
        }
    }

    private static void Unregister(TrayIcon tray)
    {
        if (Application.Current is { } application
            && TrayIcon.GetIcons(application) is { } icons)
        {
            icons.Remove(tray);
        }
    }

    internal sealed class TrayCommand : System.Windows.Input.ICommand
    {
        private readonly Action _action;

        public TrayCommand(bool enabled, Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            IsEnabled = enabled;
            _action = action;
        }

        public bool IsEnabled { get; }

        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => IsEnabled;

        public void Execute(object? parameter)
        {
            if (IsEnabled)
            {
                _action();
            }
        }
    }
}
