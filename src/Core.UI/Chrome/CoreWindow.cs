// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Core.Mvp.Composition;
using Core.Mvp.Models;
using Core.Mvp.Presentation;
using Core.Mvp.Presenters;
using Core.Diagnostics;
using Core.Mvp.Services;
using Core.Security;
using Core.Mvp.Views;
using Core.UI.Hosting;
using Core.UI.Notifications;
using Core.UI.Dialogs;
using Core.UI.Platform;
using Core.UI.Adwaita;

namespace Core.UI.Chrome;

public class CoreWindow : Window, IApplicationHost, INavigationHost, IDisposable
{
    private readonly HeaderBar _header = new();
    private readonly TabStrip _tabs = new();
    private readonly ActionBar _actions = new();
    private readonly ContentPresenter _content = new();
    private readonly NotificationHost _notifications = new();
    private readonly ConfirmDialog _dialog;
    private readonly PromptDialog _prompt;
    private readonly Button _back = new() { Content = "\u2190", IsVisible = false };
    private readonly Button _menu = new() { Content = "\u22EE" };
    private readonly WindowControls _windowControls = new();
    private readonly Border _toolbar;
    private readonly Border _busy;
    private readonly ProgressBar _busyProgress;
    private readonly IClipboardService _clipboard;
    private readonly DialogGate _dialogGate;
    private readonly Panel _contentRegion;
    private readonly Grid _regions;
    private readonly Dictionary<IView, NavigationEntry> _entries = [];
    private readonly Dictionary<string, NavigationEntry> _tabsById = new(StringComparer.Ordinal);
    private readonly Dictionary<IViewPresenter, Task> _lifecycle = [];
    private readonly Dictionary<IViewPresenter, CancellationTokenSource> _presenterTokens = [];
    private readonly HashSet<IViewPresenter> _activated = [];
    private readonly HashSet<IViewPresenter> _pendingActivation = [];
    private readonly HashSet<IViewPresenter> _initializedPresenters = [];
    private readonly ConditionalWeakTable<IViewPresenter, object?> _closedPresenters = new();
    private readonly List<NavigationEntry> _stack = [];
    private readonly ShellMenuBinder _menuBinder;
    private NavigationEntry? _activeEntry;
    private bool _snapshotCanGoBack;
    private bool _forceClose;
    private bool _closeInProgress;
    private bool _quitInProgress;
    private bool _backgroundCloseInProgress;
    private CancellationTokenSource? _backgroundCloseCancellation;
    private IInputElement? _previousFocus;
    private int _modalDepth;
    private Task? _shutdownTask;
    private readonly object _shutdownGate = new();
    private readonly Border _frame;

    public CoreWindow(ITrayService tray)
    {
        ArgumentNullException.ThrowIfNull(tray);

        Tray = tray;
        _dialog = new ConfirmDialog(BeginModal, EndModal);
        _prompt = new PromptDialog(BeginModal, EndModal);

        _dialogGate = new DialogGate();
        Dialogs = new DialogService(_dialog, _dialogGate);
        Prompts = new PromptService(_prompt, _dialogGate);
        Notifications = new NotificationService(_notifications);

        var picker = new StorageProviderFilePicker(StorageProvider);
        Files = picker;
        Folders = picker;

        _clipboard = new TopLevelClipboardService(Clipboard);

        WindowDecorations = global::Avalonia.Controls.WindowDecorations.None;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = GnomeMetrics.HeaderBarHeight;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;

        _back.Classes.Add("tool");
        ToolTip.SetTip(_back, "Back");
        AutomationProperties.SetName(_back, "Back");
        _back.Click += (_, _) => RequestBack();

        _menu.Classes.Add("flat");
        ToolTip.SetTip(_menu, "Main menu");
        AutomationProperties.SetName(_menu, "Main menu");
        _menu.Flyout = PrimaryMenu;

        _windowControls.CloseRequested += (_, _) => RequestClose();

        var end = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = GnomeMetrics.HeaderBarSpacing,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
        };
        end.Children.Add(_menu);
        end.Children.Add(_windowControls);

        _header.StartContent = _back;
        _header.EndContent = end;

        _toolbar = new Border
        {
            Padding = new Thickness(GnomeMetrics.HeaderBarHorizontalPadding, 2),
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = ThemeBrushes.Resolve("BorderBrush"),
            Child = _actions,
        };

        _regions = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*") };

        _regions.Children.Add(_header);
        _regions.Children.Add(_tabs);
        _regions.Children.Add(_toolbar);
        Grid.SetRow(_header, 0);
        Grid.SetRow(_tabs, 1);
        Grid.SetRow(_toolbar, 2);

        _busyProgress = new ProgressBar
        {
            IsIndeterminate = true,
            Width = 240,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
        };

        _busy = new Border
        {
            IsVisible = false,
            Background = ThemeBrushes.Resolve("ScrimBrush"),
            Classes = { "busy" },
            Child = _busyProgress,
        };

        _contentRegion = new Panel();
        _contentRegion.Children.Add(_content);
        _contentRegion.Children.Add(_busy);
        _contentRegion.Children.Add(_notifications);
        Grid.SetRow(_contentRegion, 3);
        _regions.Children.Add(_contentRegion);

        var root = new Panel();
        root.Children.Add(_regions);
        root.Children.Add(new ResizeGrips());
        root.Children.Add(_dialog);
        root.Children.Add(_prompt);

        _frame = new Border
        {
            Background = ThemeBrushes.Resolve("BackgroundBrush"),
            BorderBrush = ThemeBrushes.Resolve("BorderBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = ResolveWindowCornerRadius(),
            ClipToBounds = true,
            Child = root,
        };
        Content = _frame;

        PropertyChanged += (_, change) =>
        {
            if (change.Property == WindowStateProperty)
            {
                _frame.CornerRadius = ResolveWindowCornerRadius();
            }
        };
        _actions.CommandInvoked += OnCommandInvoked;
        _tabs.TabSelected += SelectTab;
        _tabs.TabCloseRequested += RequestTabClose;

        ActualThemeVariantChanged += (_, _) => ApplyTheme();
        Closing += OnClosing;

        _menuBinder = new ShellMenuBinder(this);
    }

    public IDialogService Dialogs { get; }

    public IPromptService Prompts { get; }

    public INotificationService Notifications { get; }

    public IFilePicker Files { get; }

    public IFolderPicker Folders { get; }

    IClipboardService IViewHost.Clipboard => _clipboard;

    public ITrayService Tray { get; }

    public CloseBehavior CloseBehavior { get; set; } = CloseBehavior.Quit;

    public INavigationHost Navigation => this;

    public IView? Active => _activeEntry?.View;

    public ShellSnapshot? CurrentSnapshot { get; private set; }

    public MenuFlyout PrimaryMenu { get; } = new();

    public IImage? HeaderIcon
    {
        get => _header.Icon;
        set => _header.Icon = value;
    }

    public event EventHandler<TabCloseRequestedEventArgs>? TabCloseRequested;

    public event Action? BackNavigationRequested;

    private event Action? ApplicationActivated;

    event Action? IApplicationHost.Activated
    {
        add => ApplicationActivated += value;
        remove => ApplicationActivated -= value;
    }

    public event Action<IView, string>? CommandInvoked;

    public event Func<ValueTask>? QuitRequested;

    internal event Action? BackgroundRequested;

    public Func<ValueTask<bool>>? ConfirmClose { get; set; }

    public Func<ValueTask<bool>>? ConfirmQuit { get; set; }

    internal Func<CancellationToken, ValueTask<bool>>? BackgroundCloseConfirmation { get; set; }

    internal HeaderBar Header => _header;

    internal NotificationHost NotificationsHost => _notifications;

    internal ActionBar Actions => _actions;

    internal TabStrip Tabs => _tabs;

    internal ContentPresenter ContentHost => _content;

    internal Border FrameView => _frame;

    internal Panel ContentRegion => _contentRegion;

    internal Border BusyOverlay => _busy;

    internal Button BackButton => _back;

    internal bool IsBusyVisible => _busy.IsVisible;

    public void SetSnapshot(ShellSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        RequireCommands(snapshot);

        CurrentSnapshot = snapshot;

        if (_activeEntry is { } active)
        {
            active.Snapshot = snapshot;
        }

        Apply(snapshot);
    }

    public void SetSnapshot(IViewPresenter presenter, ShellSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(presenter);
        ArgumentNullException.ThrowIfNull(snapshot);
        RequireCommands(snapshot);

        if (_closedPresenters.TryGetValue(presenter, out _))
        {
            return;
        }

        var entry = FindEntryForPresenter(presenter);

        if (entry is null)
        {
            throw new ArgumentException(
                "The presenter is not bound to this window.",
                nameof(presenter));
        }

        entry.Snapshot = snapshot;
        MarkDirty(entry.View, snapshot.IsDirty);

        if (ReferenceEquals(_activeEntry, entry))
        {
            CurrentSnapshot = snapshot;
            Apply(snapshot);
        }
    }

    public void SetApplicationMenu(CommandSet menu) => _menuBinder.SetApplicationMenu(menu);

    public void SetTabDirty(string id, bool dirty)
    {
        ArgumentNullException.ThrowIfNull(id);

        _tabs.SetDirty(id, dirty);
    }

    public void SetAbout(AboutInfo? info) => _menuBinder.SetAbout(info);

    public void SetAppearance(IAppearanceService? service) => _menuBinder.SetAppearance(service);

    public void OpenTab(string id, string title, IView view)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(view);
        RequireControl(view);

        if (_entries.TryGetValue(view, out var existingEntry) && existingEntry.TabId is null)
        {
            throw new InvalidOperationException(
                "The view is already in the navigation stack; close it before opening it as a tab.");
        }

        if (existingEntry is { TabId: { } boundId } &&
            !string.Equals(boundId, id, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "A view cannot be shown in two tabs; create a separate view per tab.");
        }

        if (_tabsById.TryGetValue(id, out var previous) && !ReferenceEquals(previous.View, view))
        {
            if (previous.Presenter is not null)
            {
                throw new InvalidOperationException(
                    "The tab id is bound to a presenter; close it before binding a different view.");
            }

            RemoveEntry(previous);
        }

        var entry = existingEntry ?? new NavigationEntry(view, id);
        _entries[view] = entry;
        _tabsById[id] = entry;
        _tabs.Open(id, title);
    }

    public void OpenTab(string id, string title, IViewPresenter presenter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(presenter);
        RequireControl(presenter.View);

        if (FindTabId(presenter) is { } otherId && !string.Equals(otherId, id, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "A presenter cannot be bound to two tabs; create a separate presenter per tab.");
        }

        if (_entries.TryGetValue(presenter.View, out var viewEntry))
        {
            if (viewEntry.TabId is null)
            {
                throw new InvalidOperationException(
                    "The view is already in the navigation stack; close it before opening it as a tab.");
            }

            if (!string.Equals(viewEntry.TabId, id, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "A view cannot be shown in two tabs; create a separate view per tab.");
            }
        }

        var previousPresenter = viewEntry?.Presenter;

        if (_tabsById.TryGetValue(id, out var previous) && !ReferenceEquals(previous.Presenter, presenter))
        {
            if (previous.Presenter is { } oldPresenter)
            {
                previous.Presenter = null;
                ClosePresenter(oldPresenter);
            }

            if (!ReferenceEquals(previous.View, presenter.View))
            {
                RemoveEntry(previous);
            }
        }

        var entry = viewEntry ?? new NavigationEntry(presenter.View, id);
        var wasActive = ReferenceEquals(_activeEntry, entry);
        entry.Presenter = presenter;
        _entries[presenter.View] = entry;
        _tabsById[id] = entry;
        BindPresenter(presenter);
        _tabs.Open(id, title);

        if (wasActive && !ReferenceEquals(previousPresenter, presenter) && ReferenceEquals(_activeEntry, entry))
        {
            entry.Busy = presenter.IsBusy;
            ActivatePresenter(presenter);
        }
    }

    public void CloseTab(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (_tabsById.TryGetValue(id, out var entry))
        {
            if (entry.View is IBusyView busyView)
            {
                busyView.BusyChanged -= OnViewBusyChanged;
            }

            RemoveEntry(entry);

            if (entry.Presenter is { } presenter)
            {
                entry.Presenter = null;
                ClosePresenter(presenter);
            }

            _tabs.Close(id);
        }

        if (_tabsById.Count == 0)
        {
            var pending = ClearStack();

            if (_activeEntry is { TabId: null } active)
            {
                _entries.Remove(active.View);
                if (active.Presenter is { } activePresenter)
                {
                    pending.Add(ClosePresenter(activePresenter));
                }
            }

            _ = pending;
            ClearNavigation();
            _menuBinder.RebuildBindings(viewCommands: null, force: true);
        }

        UpdateBack();
        UpdateBusy();
    }

    public void Push(string title, string subtitle, IView view)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(subtitle);
        ArgumentNullException.ThrowIfNull(view);
        RequireControl(view);

        if (_entries.TryGetValue(view, out var existing))
        {
            throw new InvalidOperationException(
                existing.TabId is not null
                    ? "A tab view cannot also be pushed onto the navigation stack."
                    : "The view is already in the navigation stack.");
        }

        var entry = new NavigationEntry(view, tabId: null)
        {
            Snapshot = new ShellSnapshot(title, subtitle, CommandSet.Empty),
        };

        _entries[view] = entry;

        if (_activeEntry is not null)
        {
            _stack.Add(_activeEntry);
        }

        Activate(entry);
        _header.Title = title;
        _header.Subtitle = subtitle;
        UpdateBack();
    }

    public void Push(string title, string subtitle, IViewPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(subtitle);
        ArgumentNullException.ThrowIfNull(presenter);
        RequireControl(presenter.View);

        if (FindTabId(presenter) is not null)
        {
            throw new InvalidOperationException(
                "A tab presenter cannot also be pushed onto the navigation stack.");
        }

        if (_entries.ContainsKey(presenter.View))
        {
            throw new InvalidOperationException("The presenter is already in the navigation stack.");
        }

        var entry = new NavigationEntry(presenter.View, tabId: null)
        {
            Presenter = presenter,
            Snapshot = new ShellSnapshot(title, subtitle, CommandSet.Empty),
        };

        _entries[presenter.View] = entry;
        BindPresenter(presenter);

        if (_activeEntry is not null)
        {
            _stack.Add(_activeEntry);
        }

        Activate(entry);
        _header.Title = title;
        _header.Subtitle = subtitle;
        UpdateBack();
    }

    public void Pop()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        var previous = _stack[^1];
        _stack.RemoveAt(_stack.Count - 1);
        Activate(previous, disposePrevious: true);
    }

    private void RequestBack()
    {
        if (_stack.Count > 0)
        {
            Pop();
            return;
        }

        BackNavigationRequested?.Invoke();
    }

    public ValueTask WhenIdleAsync()
    {
        var pending = _lifecycle.Values.ToArray();

        return pending.Length == 0
            ? ValueTask.CompletedTask
            : new ValueTask(Task.WhenAll(pending));
    }

    public void ShowWindow()
    {
        Show();
        Activate();
        RaiseActivated();
    }

    public void HideWindow()
    {
        Hide();
    }

    public WindowPlacement CapturePlacement() =>
        new(
            Position.X,
            Position.Y,
            double.IsFinite(Width) ? Width : 0,
            double.IsFinite(Height) ? Height : 0,
            WindowState == WindowState.Maximized);

    public void ApplyPlacement(WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);

        if (!double.IsFinite(placement.Width) ||
            !double.IsFinite(placement.Height) ||
            placement.Width <= 0 ||
            placement.Height <= 0)
        {
            return;
        }

        var width = Math.Min(placement.Width, MaxPlacementPixels);
        var height = Math.Min(placement.Height, MaxPlacementPixels);
        var x = double.IsFinite(placement.X) ? placement.X : 0;
        var y = double.IsFinite(placement.Y) ? placement.Y : 0;

        var screens = Screens.All;

        if (screens.Count > 0)
        {
            var requested = new PixelRect(ToPixel(x), ToPixel(y), ToPixel(width), ToPixel(height));
            var target = screens.FirstOrDefault(screen => Intersects(screen.WorkingArea, requested))
                ?? Screens.Primary
                ?? screens[0];
            var working = target.WorkingArea;

            width = Math.Min(width, working.Width);
            height = Math.Min(height, working.Height);
            x = Math.Clamp(x, working.X, working.Right - width);
            y = Math.Clamp(y, working.Y, working.Bottom - height);
        }

        Width = width;
        Height = height;
        Position = new PixelPoint(ToPixel(x), ToPixel(y));
        WindowState = placement.Maximized ? WindowState.Maximized : WindowState.Normal;
    }

    private const double MaxPlacementPixels = 100_000;

    private static int ToPixel(double value) =>
        (int)Math.Clamp(value, -MaxPlacementPixels, MaxPlacementPixels);

    private static bool Intersects(PixelRect left, PixelRect right) =>
        left.X < right.Right &&
        right.X < left.Right &&
        left.Y < right.Bottom &&
        right.Y < left.Bottom;

    public void Dispose()
    {
        _dialogGate.Dispose();
        Close();
        GC.SuppressFinalize(this);
    }

    public void Quit() => _ = QuitAsync().AsTask();

    public async ValueTask QuitAsync()
    {
        if (_forceClose)
        {
            await ShutdownAsync().ConfigureAwait(true);
            return;
        }

        if (_quitInProgress)
        {
            return;
        }

        _quitInProgress = true;

        try
        {
            if (ConfirmQuit is { } confirm)
            {
                if (!IsVisible)
                {
                    ShowWindow();
                }

                if (!await confirm().ConfigureAwait(true))
                {
                    return;
                }
            }

            await ForceQuitAsync().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            ReportLifecycleFailure("quit", exception);
        }
        finally
        {
            _quitInProgress = false;
        }
    }

    private async ValueTask ForceQuitAsync()
    {
        _forceClose = true;
        _backgroundCloseCancellation?.Cancel();

        if (QuitRequested is { } handlers)
        {
            foreach (var handler in handlers.GetInvocationList().Cast<Func<ValueTask>>())
            {
                try
                {
                    await handler().ConfigureAwait(true);
                }
                catch (Exception exception)
                {
                    ReportLifecycleFailure("quit", exception);
                }
            }
        }

        await ShutdownAsync().ConfigureAwait(true);
    }

    public ValueTask ShutdownAsync()
    {
        _backgroundCloseCancellation?.Cancel();
        lock (_shutdownGate)
        {
            return new ValueTask(_shutdownTask ??= ShutdownCoreAsync());
        }
    }

    private async Task ShutdownCoreAsync()
    {
        var pending = ClearStack();
        var presenters = _entries.Values
            .Select(entry => entry.Presenter)
            .Where(presenter => presenter is not null)
            .Distinct()
            .ToArray();

        foreach (var presenter in presenters)
        {
            pending.Add(ClosePresenter(presenter!));
        }

        if (pending.Count > 0)
        {
            await Task.WhenAll(pending).ConfigureAwait(true);
        }

        foreach (var entry in _entries.Values)
        {
            if (entry.View is IBusyView busyView)
            {
                busyView.BusyChanged -= OnViewBusyChanged;
            }
        }

        _tabsById.Clear();
        _entries.Clear();
        _presenterTokens.Clear();
        _activated.Clear();
        _pendingActivation.Clear();
        _initializedPresenters.Clear();
        _closedPresenters.Clear();
        _stack.Clear();
        ClearNavigation();
    }

    internal void RaiseActivated()
    {
        ApplicationActivated?.Invoke();
    }

    internal void RequestClose()
    {
        if (CloseBehavior == CloseBehavior.Background)
        {
            RequestBackgroundClose();
            return;
        }

        Close();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_forceClose)
        {
            return;
        }

        if (CloseBehavior == CloseBehavior.Background
            && !e.IsProgrammatic
            && e.CloseReason is not WindowCloseReason.ApplicationShutdown
                and not WindowCloseReason.OSShutdown)
        {
            e.Cancel = true;
            RequestBackgroundClose();
            return;
        }

        e.Cancel = true;

        if (!_closeInProgress)
        {
            _ = CloseWithShutdownAsync(ConfirmClose);
        }
    }

    private void RequestBackgroundClose()
    {
        if (_backgroundCloseInProgress || _forceClose)
        {
            return;
        }

        if (BackgroundCloseConfirmation is null)
        {
            EnterBackground();
            return;
        }

        _ = ConfirmAndEnterBackgroundAsync();
    }

    private async Task ConfirmAndEnterBackgroundAsync()
    {
        if (_backgroundCloseInProgress || _forceClose || BackgroundCloseConfirmation is not { } confirm)
        {
            return;
        }

        _backgroundCloseInProgress = true;
        using var cancellation = new CancellationTokenSource();
        _backgroundCloseCancellation = cancellation;
        try
        {
            var allowed = await confirm(cancellation.Token).ConfigureAwait(true);
            if (!allowed || _forceClose || cancellation.IsCancellationRequested)
            {
                return;
            }

            EnterBackground();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested || _forceClose)
        {
        }
        catch (Exception exception)
        {
            ReportLifecycleFailure("background close", exception);
        }
        finally
        {
            if (ReferenceEquals(_backgroundCloseCancellation, cancellation))
            {
                _backgroundCloseCancellation = null;
            }

            _backgroundCloseInProgress = false;
        }
    }

    private void EnterBackground()
    {
        Hide();
        BackgroundRequested?.Invoke();
    }

    private async Task CloseWithShutdownAsync(Func<ValueTask<bool>>? confirm)
    {
        _closeInProgress = true;

        try
        {
            if (confirm is not null && !await confirm().ConfigureAwait(true))
            {
                _closeInProgress = false;
                return;
            }

            await ShutdownAsync().ConfigureAwait(true);
            _forceClose = true;
            Close();
        }
        catch (Exception exception)
        {
            _closeInProgress = false;
            ReportLifecycleFailure("close", exception);
        }
    }

    internal void ApplyTheme()
    {
        Background = Brushes.Transparent;
        _frame.Background = ThemeBrushes.Resolve("BackgroundBrush");
        _frame.BorderBrush = ThemeBrushes.Resolve("BorderBrush");
        _frame.CornerRadius = ResolveWindowCornerRadius();
        _toolbar.BorderBrush = ThemeBrushes.Resolve("BorderBrush");
        _busy.Background = ThemeBrushes.Resolve("ScrimBrush");
        _header.ApplyTheme();
        _windowControls.ApplyTheme();
        _notifications.ApplyTheme();
        _dialog.ApplyTheme();
        _prompt.ApplyTheme();
        _actions.Rebuild(force: true);
    }

    private CornerRadius ResolveWindowCornerRadius()
    {
        if (WindowState is WindowState.Maximized or WindowState.FullScreen)
        {
            return new CornerRadius(0);
        }

        return ThemeResources.ResolveCornerRadius("WindowCornerRadius");
    }

    private void BeginModal(Control dialog)
    {
        if (_modalDepth++ > 0)
        {
            return;
        }

        _previousFocus = FocusManager?.GetFocusedElement();
        _regions.IsEnabled = false;
        _menuBinder.SuspendBindings();
    }

    private void EndModal()
    {
        if (_modalDepth == 0 || --_modalDepth > 0)
        {
            return;
        }

        _regions.IsEnabled = true;
        _menuBinder.ResumeBindings();

        if (_previousFocus is Control previous)
        {
            previous.Focus();
        }

        _previousFocus = null;
    }

    private void SelectTab(string id)
    {
        var pending = ClearStack();

        if (_activeEntry is { TabId: null } active)
        {
            if (active.View is IBusyView activeBusy)
            {
                activeBusy.BusyChanged -= OnViewBusyChanged;
            }

            _entries.Remove(active.View);

            if (active.Presenter is { } presenter)
            {
                pending.Add(ClosePresenter(presenter));
            }

            _activeEntry = null;
        }

        _ = pending;

        if (_tabsById.TryGetValue(id, out var tab))
        {
            Activate(tab);
        }
    }

    private List<Task> ClearStack()
    {
        var pending = new List<Task>();

        if (_stack.Count == 0)
        {
            return pending;
        }

        var stacked = _stack.ToArray();
        _stack.Clear();

        foreach (var entry in stacked)
        {
            if (entry.TabId is not null)
            {
                continue;
            }

            _entries.Remove(entry.View);

            if (entry.Presenter is { } presenter)
            {
                pending.Add(ClosePresenter(presenter));
            }
        }

        return pending;
    }

    private void RequestTabClose(string id)
    {
        var args = new TabCloseRequestedEventArgs(id);
        TabCloseRequested?.Invoke(this, args);

        if (!args.Cancel)
        {
            CloseTab(id);
        }
    }

    private void Activate(NavigationEntry entry, bool disposePrevious = false)
    {
        if (ReferenceEquals(_activeEntry, entry))
        {
            return;
        }

        if (_activeEntry is { } previous)
        {
            if (previous.View is IBusyView previousBusy)
            {
                previousBusy.BusyChanged -= OnViewBusyChanged;
            }

            if (previous.Presenter is { } previousPresenter)
            {
                if (disposePrevious)
                {
                    previous.Presenter = null;
                    ClosePresenter(previousPresenter);
                }
                else
                {
                    DeactivatePresenter(previousPresenter);
                }
            }

            if (disposePrevious && previous.TabId is null)
            {
                _entries.Remove(previous.View);
            }
        }

        _activeEntry = entry;
        _content.Content = entry.View as Control;

        if (entry.View is IBusyView busyView)
        {
            busyView.BusyChanged += OnViewBusyChanged;
        }

        if (entry.Presenter is { } presenter)
        {
            entry.Busy = presenter.IsBusy;
            ActivatePresenter(presenter);
        }

        if (entry.Snapshot is { } snapshot)
        {
            CurrentSnapshot = snapshot;
            Apply(snapshot);
            return;
        }

        ClearChrome();
        _menuBinder.RebuildBindings(viewCommands: null, force: true);
        UpdateBack();
        UpdateBusy();
    }

    private void RemoveEntry(NavigationEntry entry)
    {
        _entries.Remove(entry.View);
        _stack.Remove(entry);

        if (entry.TabId is { } id &&
            _tabsById.TryGetValue(id, out var current) &&
            ReferenceEquals(current, entry))
        {
            _tabsById.Remove(id);
        }
    }

    private void ClearChrome()
    {
        CurrentSnapshot = null;
        _header.Title = string.Empty;
        _header.Subtitle = string.Empty;
        _header.IsDirty = false;
        _actions.Commands = null;
        _toolbar.IsVisible = false;
        _snapshotCanGoBack = false;
        _busyProgress.IsIndeterminate = true;
    }

    private void ClearNavigation()
    {
        if (_activeEntry?.View is IBusyView activeBusy)
        {
            activeBusy.BusyChanged -= OnViewBusyChanged;
        }

        _activeEntry = null;
        _content.Content = null;
        ClearChrome();
    }

    private void MarkDirty(IView view, bool dirty)
    {
        if (_entries.TryGetValue(view, out var entry) && entry.TabId is { } id)
        {
            _tabs.SetDirty(id, dirty);
        }
    }

    private void BindPresenter(IViewPresenter presenter)
    {
        _closedPresenters.Remove(presenter);

        if (!_presenterTokens.ContainsKey(presenter))
        {
            _presenterTokens[presenter] = new CancellationTokenSource();
        }
    }

    private void ActivatePresenter(IViewPresenter presenter)
    {
        BindPresenter(presenter);
        _pendingActivation.Add(presenter);

        Enqueue(
            presenter,
            async cancellationToken =>
            {
                var activated = false;

                try
                {
                    if (_initializedPresenters.Add(presenter))
                    {
                        try
                        {
                            await presenter.InitializeAsync(cancellationToken).ConfigureAwait(true);
                        }
                        catch
                        {
                            _initializedPresenters.Remove(presenter);
                            throw;
                        }
                    }

                    await presenter.ActivateAsync(cancellationToken).ConfigureAwait(true);
                    activated = true;
                }
                finally
                {
                    var stillPending = _pendingActivation.Remove(presenter);

                    if (activated && stillPending && _presenterTokens.ContainsKey(presenter))
                    {
                        _activated.Add(presenter);
                    }
                }
            },
            "activate",
            _presenterTokens[presenter].Token);
    }

    private void DeactivatePresenter(IViewPresenter presenter)
    {
        var wasActive = _activated.Remove(presenter);
        var wasPending = _pendingActivation.Remove(presenter);

        if (!wasActive && !wasPending)
        {
            return;
        }

        Enqueue(presenter, presenter.DeactivateAsync, "deactivate", CancellationToken.None);
    }

    private Task ClosePresenter(IViewPresenter presenter)
    {
        _initializedPresenters.Remove(presenter);
        _closedPresenters.TryAdd(presenter, null);
        _presenterTokens.Remove(presenter, out var cancellation);
        var wasActive = _activated.Remove(presenter);
        var wasPending = _pendingActivation.Remove(presenter);
        cancellation?.Cancel();

        if (wasActive || wasPending)
        {
            Enqueue(presenter, presenter.DeactivateAsync, "deactivate", CancellationToken.None);
        }

        Enqueue(presenter, _ => presenter.DisposeAsync(), "dispose", CancellationToken.None);
        var pending = _lifecycle[presenter];
        _ = RemoveWhenDoneAsync(presenter, cancellation);
        return pending;
    }

    private string? FindTabId(IViewPresenter presenter)
    {
        foreach (var (id, entry) in _tabsById)
        {
            if (ReferenceEquals(entry.Presenter, presenter))
            {
                return id;
            }
        }

        return null;
    }

    private NavigationEntry? FindEntryForPresenter(IViewPresenter presenter)
    {
        foreach (var entry in _entries.Values)
        {
            if (ReferenceEquals(entry.Presenter, presenter))
            {
                return entry;
            }
        }

        return null;
    }

    private void Enqueue(
        IViewPresenter presenter,
        Func<CancellationToken, ValueTask> operation,
        string action,
        CancellationToken cancellationToken)
    {
        var previous = _lifecycle.TryGetValue(presenter, out var running) ? running : Task.CompletedTask;
        _lifecycle[presenter] = ContinueAsync(previous, operation, action, cancellationToken);
    }

    private async Task ContinueAsync(
        Task previous,
        Func<CancellationToken, ValueTask> operation,
        string action,
        CancellationToken cancellationToken)
    {
        await previous.ConfigureAwait(true);

        try
        {
            await operation(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            if (exception is not OperationCanceledException)
            {
                ReportLifecycleFailure(action, exception);
            }
        }
    }

    private async Task RemoveWhenDoneAsync(
        IViewPresenter presenter,
        CancellationTokenSource? cancellation)
    {
        try
        {
            if (_lifecycle.TryGetValue(presenter, out var task))
            {
                await task.ConfigureAwait(true);
            }
        }
        finally
        {
            _lifecycle.Remove(presenter);
            _activated.Remove(presenter);
            cancellation?.Dispose();
        }
    }

    internal void ReportLifecycleFailure(string action, Exception exception)
    {
        var message =
            $"The view could not {action}: {SecretRedaction.Scrub(LogRedaction.SingleLine(exception.Message, 256))}";
        var application = Application.Current as CoreApplication;

        if (exception is IOException or UnauthorizedAccessException or
            OperationCanceledException or ObjectDisposedException)
        {
            application?.Diagnostics?.Logger.Log(
                LogLevel.Warning,
                string.Concat(message, " (", exception.GetType().Name, ")"));
        }
        else
        {
            application?.ReportUnhandledException(exception);
        }

        Notifications.Banner(message, MessageSeverity.Error);
    }

    private void OnViewBusyChanged(bool busy)
    {
        if (_activeEntry is { } active)
        {
            active.Busy = busy;
        }

        UpdateBusy();
    }

    private void UpdateBusy()
    {
        _busy.IsVisible = (CurrentSnapshot?.Busy ?? false) || (_activeEntry?.Busy ?? false);
    }

    private void Apply(ShellSnapshot snapshot)
    {
        _header.Title = snapshot.Title;
        _header.Subtitle = snapshot.Subtitle;
        _header.IsDirty = snapshot.IsDirty && _activeEntry is { TabId: null };
        _actions.Commands = snapshot.Commands;
        _toolbar.IsVisible = snapshot.Commands.Commands.Count > 0;
        _snapshotCanGoBack = snapshot.CanGoBack;
        _menuBinder.RebuildBindings(snapshot.Commands.Commands);

        if (_activeEntry is { } active)
        {
            MarkDirty(active.View, snapshot.IsDirty);
        }

        _busyProgress.IsIndeterminate = snapshot.Progress is null;

        if (snapshot.Progress is { } progress)
        {
            _busyProgress.Value = Math.Clamp(progress, 0, 1);
        }

        UpdateBack();
        UpdateBusy();
    }

    internal Func<AboutInfo, Window> AboutFactory
    {
        set => _menuBinder.AboutFactory = value;
    }

    internal Func<IAppearanceService, Window> PreferencesFactory
    {
        set => _menuBinder.PreferencesFactory = value;
    }

    internal void OnCommandInvoked(string id) => _menuBinder.OnCommandInvoked(id);

    internal void RaiseCommandInvoked(string id)
    {
        if (_activeEntry is { } active)
        {
            CommandInvoked?.Invoke(active.View, id);
        }
    }

    private void UpdateBack()
    {
        _back.IsVisible = _stack.Count > 0 || (_snapshotCanGoBack && BackNavigationRequested is not null);
    }

    private sealed class NavigationEntry(IView view, string? tabId)
    {
        public IView View { get; } = view;

        public string? TabId { get; } = tabId;

        public IViewPresenter? Presenter { get; set; }

        public ShellSnapshot? Snapshot { get; set; }

        public bool Busy { get; set; }
    }

    private static void RequireCommands(ShellSnapshot snapshot)
    {
        if (snapshot.Commands is null || snapshot.Commands.Commands is null)
        {
            throw new ArgumentException(
                "The snapshot must carry a non-null command set and command list.",
                nameof(snapshot));
        }
    }

    private static void RequireControl(IView view)
    {
        if (view is not Control)
        {
            throw new ArgumentException(
                $"The view '{view.GetType().Name}' must be an Avalonia Control to be shown by the shell.",
                nameof(view));
        }
    }

}
