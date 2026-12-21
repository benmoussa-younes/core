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

    public List<BackgroundRequest> Requests { get; } = [];

    public List<string> StatusMessages { get; } = [];

    public bool Disposed { get; private set; }

    public ValueTask<Result<bool>> IsTrayAvailableAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Result<bool>.Success(TrayAvailable));

    public ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        return ValueTask.FromResult(Result<BackgroundRequestResult>.Success(
            new BackgroundRequestResult(true, request.Autostart)));
    }

    public ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default)
    {
        StatusMessages.Add(message);
        return ValueTask.FromResult(Result<bool>.Success(true));
    }

    public void Dispose() => Disposed = true;
}

internal sealed class FakeActionableNotifier : IActionableNotifier, IDisposable
{
    public event Action<NotificationActionEvent>? ActionInvoked;

    public List<(string Title, string Body, IReadOnlyList<NotificationAction> Actions)> Notifications { get; } = [];

    public bool Disposed { get; private set; }

    public ValueTask NotifyAsync(string title, string body, CancellationToken cancellationToken = default) =>
        ValueTask.CompletedTask;

    public ValueTask<Result<bool>> NotifyAsync(
        string title,
        string body,
        IReadOnlyList<NotificationAction> actions,
        CancellationToken cancellationToken = default)
    {
        Notifications.Add((title, body, actions));
        return ValueTask.FromResult(Result<bool>.Success(true));
    }

    public void Raise(NotificationActionEvent action) => ActionInvoked?.Invoke(action);

    public void Dispose() => Disposed = true;
}

internal class FakeHostServices : ICoreHostServices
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
