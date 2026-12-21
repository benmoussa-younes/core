// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using Core.Diagnostics;
using Core.Notifications;
using Core.Results;

namespace Core.Platform.Linux;

internal sealed class SessionBusNotifier : IActionableNotifier, IDisposable
{
    private const string Service = "org.freedesktop.Notifications";
    private const string ObjectPath = "/org/freedesktop/Notifications";
    private const string Interface = "org.freedesktop.Notifications";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(2);

    private readonly string _applicationName;
    private readonly Func<ILinuxDBusSession?> _sessionFactory;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ILinuxDBusSession? _session;
    private IDisposable? _actionSubscription;
    private IDisposable? _closedSubscription;
    private int _disposed;

    internal SessionBusNotifier(
        string applicationName = "Core",
        Func<ILinuxDBusSession?>? sessionFactory = null,
        TimeSpan? timeout = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);
        _applicationName = applicationName;
        _sessionFactory = sessionFactory ?? TmdsDBusSession.TryCreate;
        _timeout = timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(_timeout, TimeSpan.Zero);
    }

    public event Action<NotificationActionEvent>? ActionInvoked;

    public event Action<NotificationClosedEvent>? NotificationClosed;

    public async ValueTask NotifyAsync(
        string title,
        string body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(body);

        _ = await NotifyCoreAsync(new NotificationRequest(title, body), cancellationToken).ConfigureAwait(false);
    }

    public ValueTask<Result<uint>> NotifyAsync(
        string title,
        string body,
        IReadOnlyList<NotificationAction> actions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(actions);

        return NotifyAsync(new NotificationRequest(title, body, actions), cancellationToken);
    }

    public async ValueTask<Result<uint>> NotifyAsync(
        NotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Title);
        ArgumentNullException.ThrowIfNull(request.Body);

        return await NotifyCoreAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask<Result<bool>> CloseNotificationAsync(
        uint notificationId,
        CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<bool>.Failure(UnavailableError());
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return Result<bool>.Failure(UnavailableError());
            }

            var session = _session ??= CreateSession();
            if (session is null)
            {
                return Result<bool>.Failure(UnavailableError());
            }

            var call = new DBusMethodCall(
                Service,
                ObjectPath,
                Interface,
                "CloseNotification",
                [new DBusValue.Unsigned(notificationId)]);
            var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                if (ShouldReset(result.Error))
                {
                    ResetSessionLocked();
                }

                return Result<bool>.Failure(result.Error);
            }

            return Result<bool>.Success(true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetSessionLocked();
            return Result<bool>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsSessionFailure(exception))
        {
            ResetSessionLocked();
            return Result<bool>.Failure(UnavailableError());
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<Result<bool>> IsAvailableAsync(CancellationToken cancellationToken = default)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<bool>.Failure(UnavailableError());
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return Result<bool>.Failure(UnavailableError());
            }

            var session = _session ??= CreateSession();
            if (session is null)
            {
                return Result<bool>.Failure(UnavailableError());
            }

            var call = new DBusMethodCall(
                "org.freedesktop.DBus",
                "/org/freedesktop/DBus",
                "org.freedesktop.DBus",
                "NameHasOwner",
                [new DBusValue.Text(Service)],
                DBusReplyKind.Boolean);
            var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                if (ShouldReset(result.Error))
                {
                    ResetSessionLocked();
                }

                return Result<bool>.Failure(result.Error);
            }

            return result.Value is DBusValue.Flag flag
                ? Result<bool>.Success(flag.Value)
                : Result<bool>.Failure(new CoreError(
                    CoreErrorCodes.DbusFailed,
                    "The notification availability reply was malformed."));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetSessionLocked();
            return Result<bool>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsSessionFailure(exception))
        {
            ResetSessionLocked();
            return Result<bool>.Failure(UnavailableError());
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _gate.Wait();
        try
        {
            ResetSessionLocked();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private void ResetSessionLocked()
    {
        _actionSubscription?.Dispose();
        _actionSubscription = null;
        _closedSubscription?.Dispose();
        _closedSubscription = null;
        _session?.Dispose();
        _session = null;
    }

    private static bool ShouldReset(CoreError error) =>
        error.Code is CoreErrorCodes.DbusUnavailable or CoreErrorCodes.DbusTimeout;

    private static bool IsSessionFailure(Exception exception) =>
        exception is ArgumentException
            or FormatException
            or InvalidOperationException
            or NotSupportedException
            or PlatformNotSupportedException
            or DllNotFoundException
            or EntryPointNotFoundException
            or TypeInitializationException
            or IOException
            or SocketException
            or ObjectDisposedException;

    private async ValueTask<Result<uint>> NotifyCoreAsync(
        NotificationRequest request,
        CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<uint>.Failure(UnavailableError());
        }

        var notificationActions = BuildActions(request.Actions ?? []);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                return Result<uint>.Failure(UnavailableError());
            }

            var session = _session ??= CreateSession();
            if (session is null)
            {
                return Result<uint>.Failure(UnavailableError());
            }

            var subscribed = await EnsureSubscriptionsAsync(session, cancellationToken).ConfigureAwait(false);
            if (subscribed.IsFailure)
            {
                if (ShouldReset(subscribed.Error))
                {
                    ResetSessionLocked();
                }

                return Result<uint>.Failure(subscribed.Error);
            }

            var call = new DBusMethodCall(
                Service,
                ObjectPath,
                Interface,
                "Notify",
                [
                    new DBusValue.Text(LogRedaction.SingleLine(_applicationName, 128)),
                    new DBusValue.Unsigned(request.ReplaceId),
                    new DBusValue.Text(string.Empty),
                    new DBusValue.Text(LogRedaction.SingleLine(request.Title, 256)),
                    new DBusValue.Text(LogRedaction.SingleLine(request.Body, 4_096)),
                    new DBusValue.TextArray(notificationActions),
                    new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)),
                    new DBusValue.Signed(-1),
                ],
                DBusReplyKind.Unsigned);
            var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
            if (result.IsFailure)
            {
                if (ShouldReset(result.Error))
                {
                    ResetSessionLocked();
                }

                return Result<uint>.Failure(result.Error);
            }

            return result.Value is DBusValue.Unsigned id
                ? Result<uint>.Success(id.Value)
                : Result<uint>.Failure(new CoreError(
                    CoreErrorCodes.DbusFailed,
                    "The notification reply was malformed."));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetSessionLocked();
            return Result<uint>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsSessionFailure(exception))
        {
            ResetSessionLocked();
            return Result<uint>.Failure(UnavailableError());
        }
        finally
        {
            _gate.Release();
        }
    }

    private async ValueTask<Result<bool>> EnsureSubscriptionsAsync(
        ILinuxDBusSession session,
        CancellationToken cancellationToken)
    {
        if (_actionSubscription is not null && _closedSubscription is not null)
        {
            return Result<bool>.Success(true);
        }

        var actionRule = new DBusMatchRule(
            Service,
            ObjectPath,
            Interface,
            "ActionInvoked",
            DBusReplyKind.ActionInvoked);
        var action = await session
            .SubscribeAsync(actionRule, OnActionInvoked, _timeout, cancellationToken)
            .ConfigureAwait(false);
        if (action.IsFailure)
        {
            return Result<bool>.Failure(action.Error);
        }

        var closedRule = new DBusMatchRule(
            Service,
            ObjectPath,
            Interface,
            "NotificationClosed",
            DBusReplyKind.NotificationClosed);
        var closed = await session
            .SubscribeAsync(closedRule, OnNotificationClosed, _timeout, cancellationToken)
            .ConfigureAwait(false);
        if (closed.IsFailure)
        {
            action.Value.Dispose();
            return Result<bool>.Failure(closed.Error);
        }

        _actionSubscription = action.Value;
        _closedSubscription = closed.Value;
        return Result<bool>.Success(true);
    }

    private void OnActionInvoked(DBusValue body)
    {
        if (body is not DBusValue.Structure { Fields.Count: 2 } structure ||
            structure.Fields[0] is not DBusValue.Unsigned { Value: var id } ||
            structure.Fields[1] is not DBusValue.Text { Value: var action })
        {
            return;
        }

        try
        {
            ActionInvoked?.Invoke(new NotificationActionEvent(id, action));
        }
        catch (Exception)
        {
        }
    }

    private void OnNotificationClosed(DBusValue body)
    {
        if (body is not DBusValue.Structure { Fields.Count: 2 } structure ||
            structure.Fields[0] is not DBusValue.Unsigned { Value: var id } ||
            structure.Fields[1] is not DBusValue.Unsigned { Value: var reason })
        {
            return;
        }

        try
        {
            NotificationClosed?.Invoke(new NotificationClosedEvent(id, reason));
        }
        catch (Exception)
        {
        }
    }

    private ILinuxDBusSession? CreateSession()
    {
        try
        {
            return _sessionFactory();
        }
        catch (Exception exception) when (IsSessionFailure(exception))
        {
            return null;
        }
    }

    private static List<string> BuildActions(IReadOnlyList<NotificationAction> actions)
    {
        var flat = new List<string>((actions.Count * 2) + 2);
        var hasDefault = false;
        foreach (var action in actions)
        {
            if (action is null)
            {
                throw new ArgumentException("A notification action cannot be null.", nameof(actions));
            }

            if (string.IsNullOrWhiteSpace(action.Id))
            {
                throw new ArgumentException("A notification action id cannot be empty.", nameof(actions));
            }

            if (string.Equals(action.Id, NotificationAction.DefaultId, StringComparison.Ordinal))
            {
                hasDefault = true;
            }
        }

        if (!hasDefault)
        {
            flat.Add(NotificationAction.DefaultId);
            flat.Add("Open");
        }

        foreach (var action in actions)
        {
            flat.Add(LogRedaction.SingleLine(action.Id, 64));
            flat.Add(LogRedaction.SingleLine(action.Label, 128));
        }

        return flat;
    }

    private static CoreError UnavailableError() =>
        new(CoreErrorCodes.DbusUnavailable, "The session bus is not available.");

    private static CoreError TimeoutError() =>
        new(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out.");
}
