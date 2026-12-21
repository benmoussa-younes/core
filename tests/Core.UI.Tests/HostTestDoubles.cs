// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Diagnostics;
using Core.Execution;
using Core.Notifications;
using Core.Platform;
using Core.Platform.Linux;
using Core.Results;

namespace Core.UI.Tests;

internal sealed class FakeBackgroundService : IBackgroundService
{
    public bool TrayAvailable { get; set; } = true;

    public CoreError? TrayError { get; set; }

    public Func<CancellationToken, ValueTask<Result<bool>>>? TrayProbe { get; set; }

    public CoreError? RequestError { get; set; }

    public CoreError? StatusError { get; set; }

    public List<BackgroundRequest> Requests { get; } = [];

    public List<string> StatusMessages { get; } = [];

    public bool Disposed { get; private set; }

    public int DisposeCount { get; private set; }

    public ValueTask<Result<bool>> IsTrayAvailableAsync(CancellationToken cancellationToken = default)
    {
        if (TrayProbe is { } probe)
        {
            return probe(cancellationToken);
        }

        return ValueTask.FromResult(TrayError is { } error
            ? Result<bool>.Failure(error)
            : Result<bool>.Success(TrayAvailable));
    }

    public ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Add(request);

        if (RequestError is { } error)
        {
            return ValueTask.FromResult(Result<BackgroundRequestResult>.Failure(error));
        }

        return ValueTask.FromResult(Result<BackgroundRequestResult>.Success(
            new BackgroundRequestResult(true, request.Autostart)));
    }

    public ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default)
    {
        StatusMessages.Add(message);

        if (StatusError is { } error)
        {
            return ValueTask.FromResult(Result<bool>.Failure(error));
        }

        return ValueTask.FromResult(Result<bool>.Success(true));
    }

    public void Dispose()
    {
        Disposed = true;
        DisposeCount++;
    }
}

internal sealed class FakeActionableNotifier : IActionableNotifier, IDisposable
{
    public event Action<NotificationActionEvent>? ActionInvoked;

    public List<(string Title, string Body)> PlainNotifications { get; } = [];

    public List<(string Title, string Body, IReadOnlyList<NotificationAction> Actions)> Notifications { get; } = [];

    public CoreError? NotificationError { get; set; }

    public bool Disposed { get; private set; }

    public int DisposeCount { get; private set; }

    public ValueTask NotifyAsync(string title, string body, CancellationToken cancellationToken = default)
    {
        PlainNotifications.Add((title, body));
        return ValueTask.CompletedTask;
    }

    public ValueTask<Result<bool>> NotifyAsync(
        string title,
        string body,
        IReadOnlyList<NotificationAction> actions,
        CancellationToken cancellationToken = default)
    {
        Notifications.Add((title, body, actions));
        return ValueTask.FromResult(NotificationError is { } error
            ? Result<bool>.Failure(error)
            : Result<bool>.Success(true));
    }

    public void Raise(NotificationActionEvent action) => ActionInvoked?.Invoke(action);

    public void Dispose()
    {
        Disposed = true;
        DisposeCount++;
    }
}

internal class FakeHostServices : ICoreHostServices, IDisposable
{
    private readonly LinuxCoreHostServices _inner = new();
    private readonly ISystemNotifier? _notifier;

    public FakeHostServices(ISystemNotifier? notifier = null)
    {
        _notifier = notifier;
    }

    public IProcessRunner Processes => _inner.Processes;

    public ISystemLinkLauncher Links => _inner.Links;

    public IApplicationLogger CreateLogger(string path, long maxBytes, int retainedFiles) =>
        _inner.CreateLogger(path, maxBytes, retainedFiles);

    public IOperationJournal CreateJournal(string path, long maxBytes, int retainedFiles) =>
        _inner.CreateJournal(path, maxBytes, retainedFiles);

    public ICrashLog CreateCrashLog(string path, long maxBytes, int retainedFiles, int maximumLines) =>
        _inner.CreateCrashLog(path, maxBytes, retainedFiles, maximumLines);

    public ISingleInstance CreateSingleInstance(string socketPath) => _inner.CreateSingleInstance(socketPath);

    public ISystemNotifier CreateNotifier(string application) =>
        _notifier ?? _inner.CreateNotifier(application);

    public void PrepareStateDirectory(string path) => _inner.PrepareStateDirectory(path);

    public void Dispose() => _inner.Dispose();
}

internal sealed class FakeBackgroundHostServices : FakeHostServices, IBackgroundHostServices
{
    public FakeBackgroundHostServices(IBackgroundService background, ISystemNotifier? notifier = null)
        : base(notifier)
    {
        Background = background;
    }

    public IBackgroundService Background { get; }
}
