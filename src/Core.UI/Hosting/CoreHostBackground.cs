// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Threading;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.Notifications;
using Core.Platform;
using Core.Results;
using Core.UI.Chrome;
using Core.UI.Tray;

namespace Core.UI.Hosting;

internal sealed class CoreHostBackground : IBackgroundController, IDisposable
{
    private readonly IBackgroundService? _service;
    private readonly object _gate = new();
    private TrayService? _tray;
    private CoreWindow? _window;
    private CloseBehavior _closeBehavior;
    private string? _pendingToolTip;
    private CommandSet? _pendingMenu;
    private int _trayAvailable;
    private int _disposed;

    internal CoreHostBackground(IBackgroundService? service)
    {
        _service = service;
        _closeBehavior = CloseBehavior.Quit;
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

    public event Action? BackgroundRequested;

    public event Action<NotificationActionEvent>? NotificationActionInvoked;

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

    public ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return ValueTask.FromResult(Result<BackgroundRequestResult>.Failure(UnavailableError()));
        }

        return _service is null
            ? ValueTask.FromResult(Result<BackgroundRequestResult>.Failure(UnavailableError()))
            : _service.RequestBackgroundAsync(request, cancellationToken);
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

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _service?.Dispose();
    }

    internal void Attach(CoreWindow window, TrayService tray)
    {
        _window = window;
        _tray = tray;
        window.CloseBehavior = _closeBehavior;

        if (_pendingToolTip is { } toolTip && _pendingMenu is { } menu)
        {
            _pendingToolTip = null;
            _pendingMenu = null;
            tray.Show(toolTip, menu);
        }
    }

    internal void RaiseBackgroundRequested() => BackgroundRequested?.Invoke();

    internal void RaiseNotificationAction(NotificationActionEvent action) =>
        NotificationActionInvoked?.Invoke(action);

    private void StartTrayProbe()
    {
        if (_service is null)
        {
            return;
        }

        ValueTask<Result<bool>> probe;
        try
        {
            probe = _service.IsTrayAvailableAsync();
        }
        catch (Exception exception) when (IsProbeFailure(exception))
        {
            return;
        }

        if (probe.IsCompletedSuccessfully)
        {
            Apply(probe.Result);
            return;
        }

        _ = CompleteProbeAsync(probe);
    }

    private async Task CompleteProbeAsync(ValueTask<Result<bool>> probe)
    {
        try
        {
            Apply(await probe.ConfigureAwait(false));
        }
        catch (Exception exception) when (IsProbeFailure(exception))
        {
        }
    }

    private void Apply(Result<bool> result)
    {
        if (!result.IsSuccess || !result.Value)
        {
            return;
        }

        Volatile.Write(ref _trayAvailable, 1);
        if (Dispatcher.UIThread.CheckAccess())
        {
            _tray?.Refresh();
        }
        else
        {
            Dispatcher.UIThread.Post(() => _tray?.Refresh());
        }
    }

    private static bool IsProbeFailure(Exception exception) =>
        exception is InvalidOperationException
            or ObjectDisposedException
            or TimeoutException
            or OperationCanceledException;

    private static CoreError UnavailableError() =>
        new(CoreErrorCodes.BackgroundUnavailable, "The background service is not available.");
}
