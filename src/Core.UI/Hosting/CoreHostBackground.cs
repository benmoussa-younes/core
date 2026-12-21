// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Threading;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.Notifications;
using Core.Platform;
using Core.Results;
using Core.UI.Chrome;
using Core.UI.Platform;
using Core.UI.Tray;

namespace Core.UI.Hosting;

internal sealed class CoreHostBackground : IBackgroundController, IDisposable
{
    private readonly IBackgroundService? _service;
    private readonly ISystemNotifier? _notifier;
    private readonly IActionableNotifier? _actionableNotifier;
    private readonly CancellationTokenSource _lifetime = new();
    private TrayService? _tray;
    private CoreWindow? _window;
    private CloseBehavior _closeBehavior = CloseBehavior.Quit;
    private string? _pendingToolTip;
    private CommandSet? _pendingMenu;
    private int _trayAvailable;
    private int _disposed;

    internal CoreHostBackground(IBackgroundService? service, ISystemNotifier? notifier)
    {
        _service = service;
        _notifier = notifier;
        _actionableNotifier = notifier as IActionableNotifier;
        StartTrayProbe();
    }

    public CloseBehavior CloseBehavior
    {
        get => _closeBehavior;
        set
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _closeBehavior = value;
            if (_window is { } window)
            {
                window.CloseBehavior = value;
            }
        }
    }

    public bool IsTrayAvailable => Volatile.Read(ref _trayAvailable) == 1;

    public Func<CancellationToken, ValueTask<bool>>? BackgroundCloseRequested { get; set; }

    internal Func<CoreWindow, string> WindowIdentity { get; set; } = PortalWindowIdentity.FromWindow;

    public event Action? BackgroundRequested;

    public event Action<bool>? TrayAvailabilityChanged;

    public event Action? TrayActivated;

    public event Action<NotificationActionEvent>? NotificationActionInvoked;

    public event Action<NotificationClosedEvent>? NotificationClosed;

    public void ShowTray(string toolTip, CommandSet menu)
    {
        ArgumentNullException.ThrowIfNull(toolTip);
        ArgumentNullException.ThrowIfNull(menu);

        if (_tray is { } tray)
        {
            tray.Show(toolTip, menu);
            return;
        }

        _pendingToolTip = toolTip;
        _pendingMenu = menu;
    }

    public void HideTray()
    {
        _pendingToolTip = null;
        _pendingMenu = null;
        _tray?.Hide();
    }

    public void ShowWindow() => _window?.ShowWindow();

    public ValueTask<Result<bool>> RefreshTrayAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        if (_service is null)
        {
            SetTrayAvailable(false);
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        ValueTask<Result<bool>> probe;
        try
        {
            probe = _service.IsTrayAvailableAsync(cancellationToken);
        }
        catch (Exception exception) when (IsProbeFailure(exception))
        {
            SetTrayAvailable(false);
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        if (probe.IsCompletedSuccessfully)
        {
            return ValueTask.FromResult(ApplyTrayResult(probe.Result));
        }

        return CompleteTrayRefreshAsync(probe);
    }

    public async ValueTask<Result<BackgroundCapabilities>> GetCapabilitiesAsync(
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<BackgroundCapabilities>.Failure(UnavailableError());
        }

        var capabilities = new BackgroundCapabilities(
            PortalAvailable: false,
            PortalVersion: 0,
            BackgroundSupported: false,
            AutostartSupported: false,
            StatusSupported: false,
            TrayAvailable: IsTrayAvailable,
            NotificationsAvailable: false);

        if (_service is not null)
        {
            var result = await _service.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                capabilities = result.Value;
            }
        }

        var notifications = await NotificationAvailableAsync(
            capabilities.NotificationsAvailable,
            cancellationToken).ConfigureAwait(false);
        capabilities = capabilities with { NotificationsAvailable = notifications };
        if (capabilities.TrayAvailable != IsTrayAvailable)
        {
            SetTrayAvailable(capabilities.TrayAvailable);
        }

        return Result<BackgroundCapabilities>.Success(capabilities);
    }

    public ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<BackgroundRequestResult>.Failure(UnavailableError()));
        }

        if (_service is null)
        {
            return ValueTask.FromResult(Result<BackgroundRequestResult>.Failure(UnavailableError()));
        }

        var effective = request;
        if (string.IsNullOrWhiteSpace(request.ParentWindow) && _window is { } window)
        {
            var parent = WindowIdentity(window);
            if (parent.Length > 0)
            {
                effective = request with { ParentWindow = parent };
            }
        }

        return _service.RequestBackgroundAsync(effective, cancellationToken);
    }

    public ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        return _service is null
            ? ValueTask.FromResult(Result<bool>.Failure(UnavailableError()))
            : _service.SetStatusAsync(message, cancellationToken);
    }

    public ValueTask<Result<bool>> ClearStatusAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        return _service is null
            ? ValueTask.FromResult(Result<bool>.Failure(UnavailableError()))
            : _service.ClearStatusAsync(cancellationToken);
    }

    public ValueTask<Result<uint>> NotifyAsync(
        NotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<uint>.Failure(UnavailableError()));
        }

        return _actionableNotifier is null
            ? ValueTask.FromResult(Result<uint>.Failure(NotificationUnavailableError()))
            : _actionableNotifier.NotifyAsync(request, cancellationToken);
    }

    public ValueTask<Result<bool>> CloseNotificationAsync(
        uint notificationId,
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<bool>.Failure(UnavailableError()));
        }

        return _actionableNotifier is null
            ? ValueTask.FromResult(Result<bool>.Failure(NotificationUnavailableError()))
            : _actionableNotifier.CloseNotificationAsync(notificationId, cancellationToken);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _lifetime.Cancel();
        _tray = null;
        _window = null;
        _service?.Dispose();
        _lifetime.Dispose();
    }

    internal void Attach(CoreWindow window, TrayService tray)
    {
        _window = window;
        _tray = tray;
        window.CloseBehavior = _closeBehavior;
        window.BackgroundCloseConfirmation = ConfirmBackgroundCloseAsync;

        if (_pendingToolTip is { } toolTip && _pendingMenu is { } menu)
        {
            _pendingToolTip = null;
            _pendingMenu = null;
            tray.Show(toolTip, menu);
        }
    }

    internal void RaiseBackgroundRequested() => BackgroundRequested?.Invoke();

    internal void RaiseTrayActivated() => TrayActivated?.Invoke();

    internal void RaiseNotificationAction(NotificationActionEvent action) =>
        NotificationActionInvoked?.Invoke(action);

    internal void RaiseNotificationClosed(NotificationClosedEvent notification) =>
        NotificationClosed?.Invoke(notification);

    private async ValueTask<bool> ConfirmBackgroundCloseAsync(CancellationToken cancellationToken)
    {
        return BackgroundCloseRequested is { } handler
            ? await handler(cancellationToken).ConfigureAwait(false)
            : true;
    }

    private async ValueTask<Result<bool>> CompleteTrayRefreshAsync(ValueTask<Result<bool>> probe)
    {
        try
        {
            return ApplyTrayResult(await probe.ConfigureAwait(false));
        }
        catch (Exception exception) when (IsProbeFailure(exception))
        {
            SetTrayAvailable(false);
            return Result<bool>.Failure(UnavailableError());
        }
    }

    private Result<bool> ApplyTrayResult(Result<bool> result)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<bool>.Failure(UnavailableError());
        }

        SetTrayAvailable(result.IsSuccess && result.Value);
        return result;
    }

    private async ValueTask<bool> NotificationAvailableAsync(
        bool fallback,
        CancellationToken cancellationToken)
    {
        if (_notifier is null)
        {
            return false;
        }

        if (_notifier is not INotifierStatus status)
        {
            return fallback;
        }

        try
        {
            var result = await status.IsAvailableAsync(cancellationToken).ConfigureAwait(false);
            return result.IsSuccess && result.Value;
        }
        catch (Exception exception) when (IsProbeFailure(exception))
        {
            return false;
        }
    }

    private void StartTrayProbe()
    {
        if (_service is null)
        {
            return;
        }

        _ = RefreshTrayAvailabilityAsync(_lifetime.Token).AsTask();
    }

    private void SetTrayAvailable(bool available)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var previous = Volatile.Read(ref _trayAvailable) == 1;
        if (previous == available)
        {
            return;
        }

        Volatile.Write(ref _trayAvailable, available ? 1 : 0);
        if (Dispatcher.UIThread.CheckAccess())
        {
            ApplyTrayAvailability(available);
        }
        else
        {
            Dispatcher.UIThread.Post(() => ApplyTrayAvailability(available));
        }
    }

    private void ApplyTrayAvailability(bool available)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        _tray?.Refresh();
        TrayAvailabilityChanged?.Invoke(available);
    }

    private static bool IsProbeFailure(Exception exception) =>
        exception is InvalidOperationException
            or ObjectDisposedException
            or TimeoutException
            or OperationCanceledException;

    private static CoreError UnavailableError() =>
        new(CoreErrorCodes.BackgroundUnavailable, "The background service is not available.");

    private static CoreError NotificationUnavailableError() =>
        new(CoreErrorCodes.NotificationUnavailable, "The notification service is not available.");
}
