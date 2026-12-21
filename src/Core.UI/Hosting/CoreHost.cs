// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.Threading;
using Core.UI.Chrome;
using Core.UI.Tray;
using Core.Diagnostics;
using Core.Execution;
using Core.Mvp.Services;
using Core.Notifications;
using Core.Paths;
using Core.Platform;
using Core.Primitives;
using Core.Results;

namespace Core.UI.Hosting;

public sealed class CoreHost : IAsyncDisposable
{
    private readonly CoreDiagnostics _diagnostics;
    private readonly ISingleInstance? _singleInstance;
    private readonly IProcessRunner _processes;
    private readonly ISystemLinkLauncher _links;
    private readonly ISystemNotifier _notifier;
    private readonly IBackgroundService? _background;
    private readonly IActionableNotifier? _actionableNotifier;
    private readonly CloseBehavior _closeBehavior;
    private readonly CancellationTokenSource _stopping = new();
    private readonly object _shutdownGate = new();
    private TrayService? _tray;
    private CoreWindow? _window;
    private CoreApplication? _attachedApplication;
    private Action<Exception>? _applicationHandler;
    private Action<Exception>? _previousApplicationHandler;
    private bool _started;
    private int _trayProbeStarted;
    private int _trayAvailable;
    private int _disposed;
    private Task? _shutdownTask;

    private CoreHost(
        CoreDiagnostics diagnostics,
        ISingleInstance? singleInstance,
        IProcessRunner processes,
        ISystemLinkLauncher links,
        ISystemNotifier notifier,
        IBackgroundService? background,
        CloseBehavior closeBehavior)
    {
        Paths = diagnostics.Paths;
        _diagnostics = diagnostics;
        _singleInstance = singleInstance;
        _processes = processes;
        _links = links;
        _notifier = notifier;
        _background = background;
        _closeBehavior = closeBehavior;
        _actionableNotifier = notifier as IActionableNotifier;

        if (_actionableNotifier is not null)
        {
            _actionableNotifier.ActionInvoked += OnNotificationActionInvoked;
        }

        if (singleInstance is not null)
        {
            singleInstance.Activated += OnActivated;
        }
    }

    public ApplicationPaths Paths { get; }

    public IApplicationLogger Logger => _diagnostics.Logger;

    public IOperationJournal Journal => _diagnostics.Journal;

    public ICrashLog CrashLog => _diagnostics.CrashLog;

    public IProcessRunner Processes => _processes;

    public ISystemLinkLauncher Links => _links;

    public ISystemNotifier Notifier => _notifier;

    public IBackgroundService? Background => _background;

    public ISingleInstance? SingleInstance => _singleInstance;

    public CancellationToken Stopping => _stopping.Token;

    public CoreWindow Window =>
        _window ?? throw new InvalidOperationException("Create the window before using it.");

    public event Action? ActivationRequested;

    public event Action<byte[]>? Activated;

    public event Action<string>? TrayCommandInvoked;

    public event Action<NotificationActionEvent>? NotificationActionInvoked;

    public event Func<ValueTask>? QuitRequested;

    public static Result<CoreHost> Create(CoreHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Platform is null)
        {
            return Result<CoreHost>.Failure(new CoreError(
                CoreErrorCodes.HostPlatformRequired,
                "A host needs an explicit platform composition; the caller supplies CorePlatform."));
        }

        var services = options.Platform.HostServices;

        if (services is null)
        {
            return Result<CoreHost>.Failure(new CoreError(
                CoreErrorCodes.HostPlatformRequired,
                "A host needs a platform composition that supplies the host services."));
        }

        var directories = options.Platform.Paths.Resolve();

        if (directories.TryGetError(out var directoryError))
        {
            return Result<CoreHost>.Failure(directoryError);
        }

        var runtimeDirectory = directories.Value.RuntimeDirectory;

        if (options.SingleInstance &&
            (string.IsNullOrWhiteSpace(runtimeDirectory) || !Path.IsPathRooted(runtimeDirectory)))
        {
            return Result<CoreHost>.Failure(new CoreError(
                CoreErrorCodes.HostRuntimeDirectoryUnset,
                "A single-instance host needs an absolute XDG_RUNTIME_DIR; disable the lock explicitly to run without one."));
        }

        var created = CoreDiagnostics.Create(directories.Value, options);

        if (created.TryGetError(out var diagnosticsError))
        {
            return Result<CoreHost>.Failure(diagnosticsError);
        }

        var diagnostics = created.Value;
        ISingleInstance? singleInstance = null;

        try
        {
            if (options.SingleInstance)
            {
                var socketName = options.IncludeUserInSingleInstanceName
                    ? SingleInstanceSocketName.For(
                        options.Vendor,
                        options.Application,
                        PathComponent.Validate(Environment.UserName).ValueOr("user"))
                    : SingleInstanceSocketName.For(options.Vendor, options.Application);
                var socketPath = Path.Combine(runtimeDirectory!, socketName);
                singleInstance = services.CreateSingleInstance(socketPath);
            }

            return Result<CoreHost>.Success(new CoreHost(
                diagnostics,
                singleInstance,
                services.Processes,
                services.Links,
                services.CreateNotifier(options.Application),
                options.Platform.Background,
                options.CloseBehavior));
        }
        catch (ArgumentException exception)
        {
            diagnostics.Dispose();
            singleInstance?.Dispose();

            return Result<CoreHost>.Failure(new CoreError(
                CoreErrorCodes.HostSocketPathInvalid,
                PathRedaction.ForMessage(exception.Message)));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            PlatformNotSupportedException)
        {
            diagnostics.Dispose();
            singleInstance?.Dispose();

            return Result<CoreHost>.Failure(new CoreError(
                CoreErrorCodes.HostStateUnwritable,
                $"The state directory '{PathRedaction.ForMessage(diagnostics.Paths.StateDirectory)}' could not be created."));
        }
    }

    public bool TryStart()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (_started)
        {
            return true;
        }

        try
        {
            if (_singleInstance is not null && !_singleInstance.TryAcquire())
            {
                return false;
            }
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or SocketException
                or ArgumentException or PlatformNotSupportedException)
        {
            _diagnostics.Logger.Log(
                LogLevel.Error,
                $"The single-instance lock could not start: {exception.GetType().Name}.");
            return false;
        }

        _started = true;
        _diagnostics.Logger.Log(LogLevel.Information, "application started");
        return true;
    }

    public CoreWindow CreateWindow(WindowIcon? trayIcon = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (_window is not null)
        {
            throw new InvalidOperationException("The window has already been created.");
        }

        _tray = new TrayService(
            trayIcon,
            id => DispatchToUi(() => TrayCommandInvoked?.Invoke(id)),
            () => Volatile.Read(ref _trayAvailable) == 1);
        StartTrayProbe();
        _window = new CoreWindow(_tray)
        {
            CloseBehavior = _closeBehavior,
        };
        _window.QuitRequested += ForwardQuitAsync;
        return _window;
    }

    private async ValueTask ForwardQuitAsync()
    {
        if (QuitRequested is not { } handlers)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList().Cast<Func<ValueTask>>())
        {
            try
            {
                await handler().ConfigureAwait(true);
            }
            catch (Exception exception)
            {
                _diagnostics.Logger.Log(
                    LogLevel.Error,
                    $"A quit handler failed: {exception.GetType().Name}.");
            }
        }
    }

    public void Attach(CoreApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        lock (_shutdownGate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

            Detach();

            _attachedApplication = application;
            _previousApplicationHandler = application.UnhandledExceptionHandler;

            Action<Exception> handler = exception =>
            {
                _diagnostics.Report(exception);
                _previousApplicationHandler?.Invoke(exception);
            };

            _applicationHandler = handler;
            application.UnhandledExceptionHandler = handler;
        }
    }

    public ValueTask ShutdownAsync()
    {
        lock (_shutdownGate)
        {
            if (_shutdownTask is null)
            {
                Interlocked.Exchange(ref _disposed, 1);
                _shutdownTask = ShutdownCoreAsync();
            }

            return new ValueTask(_shutdownTask);
        }
    }

    private async Task ShutdownCoreAsync()
    {
        try
        {
            _stopping.Cancel();

            if (_window is not null)
            {
                await _window.ShutdownAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            Detach();

            if (_actionableNotifier is not null)
            {
                _actionableNotifier.ActionInvoked -= OnNotificationActionInvoked;
            }

            try
            {
                _tray?.Dispose();
            }
            finally
            {
                try
                {
                    if (_notifier is IDisposable disposableNotifier)
                    {
                        disposableNotifier.Dispose();
                    }
                }
                finally
                {
                    try
                    {
                        _background?.Dispose();
                    }
                    finally
                    {
                        try
                        {
                            _singleInstance?.Dispose();
                        }
                        finally
                        {
                            try
                            {
                                _diagnostics.Dispose();
                            }
                            finally
                            {
                                _stopping.Dispose();
                            }
                        }
                    }
                }
            }
        }
    }

    public ValueTask DisposeAsync() => ShutdownAsync();

    internal void OnActivated(ReadOnlyMemory<byte> payload)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var copy = payload.IsEmpty ? [] : payload.ToArray();

        if (_window is null)
        {
            Raise(copy);
            return;
        }

        DispatchToUi(() =>
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            _window?.ShowWindow();
            Raise(copy);
        });

        void Raise(byte[] bytes)
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            if (bytes.Length == 0)
            {
                ActivationRequested?.Invoke();
                return;
            }

            Activated?.Invoke(bytes);
        }
    }

    private void StartTrayProbe()
    {
        if (Interlocked.Exchange(ref _trayProbeStarted, 1) == 1 || _background is null)
        {
            return;
        }

        ValueTask<Result<bool>> probe;
        try
        {
            probe = _background.IsTrayAvailableAsync();
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ObjectDisposedException or TimeoutException or OperationCanceledException)
        {
            return;
        }

        if (probe.IsCompletedSuccessfully)
        {
            ApplyTrayProbeResult(probe.Result);
            return;
        }

        _ = CompleteTrayProbeAsync(probe);
    }

    private async Task CompleteTrayProbeAsync(ValueTask<Result<bool>> probe)
    {
        try
        {
            ApplyTrayProbeResult(await probe.ConfigureAwait(false));
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ObjectDisposedException or TimeoutException or OperationCanceledException)
        {
        }
    }

    private void ApplyTrayProbeResult(Result<bool> result)
    {
        if (!result.IsSuccess || !result.Value)
        {
            return;
        }

        Volatile.Write(ref _trayAvailable, 1);
        DispatchToUi(() => _tray?.Refresh());
    }

    private void OnNotificationActionInvoked(NotificationActionEvent action)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        DispatchToUi(() =>
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return;
            }

            if (string.Equals(action.Action, NotificationAction.DefaultId, StringComparison.Ordinal))
            {
                _window?.ShowWindow();
                return;
            }

            NotificationActionInvoked?.Invoke(action);
        });
    }

    private void Detach()
    {
        if (_attachedApplication is { } application &&
            ReferenceEquals(application.UnhandledExceptionHandler, _applicationHandler))
        {
            application.UnhandledExceptionHandler = _previousApplicationHandler;
        }

        _attachedApplication = null;
        _applicationHandler = null;
        _previousApplicationHandler = null;
    }

    private static void DispatchToUi(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.Post(action);
    }
}
