// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using Core.Platform;
using Core.Results;

namespace Core.Platform.Linux;

internal sealed class LinuxBackgroundService : IBackgroundService
{
    private const string WatcherName = "org.kde.StatusNotifierWatcher";
    private const string PortalService = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";
    private const string BackgroundInterface = "org.freedesktop.portal.Background";
    private const string RequestInterface = "org.freedesktop.portal.Request";
    private const string PropertiesInterface = "org.freedesktop.DBus.Properties";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DefaultResponseTimeout = TimeSpan.FromSeconds(60);

    private readonly Func<ILinuxDBusSession?> _sessionFactory;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _responseTimeout;
    private readonly object _sessionGate = new();
    private ILinuxDBusSession? _session;
    private int _disposed;

    public LinuxBackgroundService()
        : this(TmdsDBusSession.TryCreate, DefaultTimeout, DefaultResponseTimeout)
    {
    }

    internal LinuxBackgroundService(
        Func<ILinuxDBusSession?> sessionFactory,
        TimeSpan? timeout = null,
        TimeSpan? responseTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(sessionFactory);
        _sessionFactory = sessionFactory;
        _timeout = timeout ?? DefaultTimeout;
        _responseTimeout = responseTimeout ?? DefaultResponseTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(_timeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(_responseTimeout, TimeSpan.Zero);
    }

    internal TimeSpan ResponseTimeout => _responseTimeout;

    public async ValueTask<Result<bool>> IsTrayAvailableAsync(CancellationToken cancellationToken = default)
    {
        var session = GetSession();
        if (session is null)
        {
            return Result<bool>.Failure(UnavailableError());
        }

        var call = new DBusMethodCall(
            "org.freedesktop.DBus",
            "/org/freedesktop/DBus",
            "org.freedesktop.DBus",
            "NameHasOwner",
            [new DBusValue.Text(WatcherName)],
            DBusReplyKind.Boolean);
        var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
        if (result.IsFailure)
        {
            ResetSessionIfUnhealthy(session, result.Error);
            return Result<bool>.Failure(result.Error);
        }

        return result.Value is DBusValue.Flag flag
            ? Result<bool>.Success(flag.Value)
            : Result<bool>.Failure(FailedError());
    }

    public async ValueTask<Result<BackgroundCapabilities>> GetCapabilitiesAsync(
        CancellationToken cancellationToken = default)
    {
        var session = GetSession();
        if (session is null)
        {
            return Result<BackgroundCapabilities>.Success(EmptyCapabilities());
        }

        var tray = await ProbeNameOwnerAsync(session, WatcherName, cancellationToken).ConfigureAwait(false);
        var notifications = await ProbeNameOwnerAsync(
            session,
            "org.freedesktop.Notifications",
            cancellationToken).ConfigureAwait(false);
        var version = await GetPortalVersionAsync(session, cancellationToken).ConfigureAwait(false);
        if (version.IsFailure)
        {
            ResetSessionIfUnhealthy(session, version.Error);
            return Result<BackgroundCapabilities>.Success(EmptyCapabilities(tray, notifications));
        }

        return Result<BackgroundCapabilities>.Success(new BackgroundCapabilities(
            PortalAvailable: true,
            PortalVersion: version.Value,
            BackgroundSupported: version.Value >= 1,
            AutostartSupported: version.Value >= 1,
            StatusSupported: version.Value >= 2,
            TrayAvailable: tray,
            NotificationsAvailable: notifications));
    }

    public async ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Reason);

        var reason = TextSanitizer.Sanitize(request.Reason, 256);
        if (reason.Length == 0)
        {
            return Result<BackgroundRequestResult>.Failure(InvalidRequestError());
        }

        var handleToken = request.HandleToken;
        if (handleToken is null)
        {
            handleToken = string.Concat("core_", Guid.NewGuid().ToString("N"));
        }
        else if (!IsValidHandleToken(handleToken))
        {
            return Result<BackgroundRequestResult>.Failure(InvalidRequestError());
        }

        var responseTimeout = request.ResponseTimeout ?? _responseTimeout;
        if (responseTimeout <= TimeSpan.Zero)
        {
            return Result<BackgroundRequestResult>.Failure(InvalidRequestError());
        }

        var session = GetSession();
        if (session is null)
        {
            return Result<BackgroundRequestResult>.Failure(UnavailableError());
        }

        var uniqueName = await session
            .GetUniqueNameAsync(_timeout, cancellationToken)
            .ConfigureAwait(false);
        if (uniqueName.IsFailure)
        {
            ResetSessionIfUnhealthy(session, uniqueName.Error);
            return Result<BackgroundRequestResult>.Failure(uniqueName.Error);
        }

        var sender = uniqueName.Value.TrimStart(':').Replace('.', '_');
        var handlePath = string.Concat(
            "/org/freedesktop/portal/desktop/request/",
            sender,
            "/",
            handleToken);
        var response = new TaskCompletionSource<DBusValue>(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscriptionResult = await session
            .SubscribeAsync(
                new DBusMatchRule(null, handlePath, RequestInterface, "Response", DBusReplyKind.RequestResponse),
                body => response.TrySetResult(body),
                _timeout,
                cancellationToken)
            .ConfigureAwait(false);
        if (subscriptionResult.IsFailure)
        {
            ResetSessionIfUnhealthy(session, subscriptionResult.Error);
            return Result<BackgroundRequestResult>.Failure(subscriptionResult.Error);
        }

        using var subscription = subscriptionResult.Value;
        var options = new Dictionary<string, DBusValue>(StringComparer.Ordinal)
        {
            ["handle_token"] = new DBusValue.Text(handleToken),
            ["reason"] = new DBusValue.Text(reason),
        };
        if (request.Autostart)
        {
            options["autostart"] = new DBusValue.Flag(true);
        }

        var call = new DBusMethodCall(
            PortalService,
            PortalPath,
            BackgroundInterface,
            "RequestBackground",
            [
                new DBusValue.Text(TextSanitizer.Sanitize(request.ParentWindow, 128)),
                new DBusValue.Dictionary(options),
            ],
            DBusReplyKind.Path);
        var callResult = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
        if (callResult.IsFailure)
        {
            ResetSessionIfUnhealthy(session, callResult.Error);
            return Result<BackgroundRequestResult>.Failure(callResult.Error);
        }

        if (callResult.Value is not DBusValue.Path returnedPath ||
            !string.Equals(returnedPath.Value, handlePath, StringComparison.Ordinal))
        {
            return Result<BackgroundRequestResult>.Failure(FailedError());
        }

        DBusValue body;
        try
        {
            body = await response.Task.WaitAsync(responseTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetSessionIfUnhealthy(session, TimeoutError());
            return Result<BackgroundRequestResult>.Failure(TimeoutError());
        }
        catch (TimeoutException)
        {
            ResetSessionIfUnhealthy(session, TimeoutError());
            return Result<BackgroundRequestResult>.Failure(TimeoutError());
        }

        return ParseResponse(body);
    }

    public async ValueTask<Result<bool>> SetStatusAsync(
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var sanitized = TextSanitizer.Sanitize(message, 96);
        if (sanitized.Length == 0)
        {
            return Result<bool>.Failure(InvalidRequestError());
        }

        return await SendStatusAsync(sanitized, cancellationToken).ConfigureAwait(false);
    }

    public ValueTask<Result<bool>> ClearStatusAsync(CancellationToken cancellationToken = default) =>
        SendStatusAsync(string.Empty, cancellationToken);

    private async ValueTask<Result<bool>> SendStatusAsync(string message, CancellationToken cancellationToken)
    {
        var session = GetSession();
        if (session is null)
        {
            return Result<bool>.Failure(UnavailableError());
        }

        var version = await GetPortalVersionAsync(session, cancellationToken).ConfigureAwait(false);
        if (version.IsFailure)
        {
            ResetSessionIfUnhealthy(session, version.Error);
            return Result<bool>.Failure(version.Error);
        }

        if (version.Value < 2)
        {
            return Result<bool>.Failure(new CoreError(
                CoreErrorCodes.DbusUnsupported,
                "The background portal does not support SetStatus."));
        }

        var options = new Dictionary<string, DBusValue>(StringComparer.Ordinal)
        {
            ["message"] = new DBusValue.Text(message),
        };
        var call = new DBusMethodCall(
            PortalService,
            PortalPath,
            BackgroundInterface,
            "SetStatus",
            [new DBusValue.Dictionary(options)]);
        var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
        if (result.IsFailure)
        {
            ResetSessionIfUnhealthy(session, result.Error);
            return Result<bool>.Failure(result.Error);
        }

        return Result<bool>.Success(true);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        ILinuxDBusSession? session;
        lock (_sessionGate)
        {
            session = _session;
            _session = null;
        }

        session?.Dispose();
    }

    private async ValueTask<bool> ProbeNameOwnerAsync(
        ILinuxDBusSession session,
        string name,
        CancellationToken cancellationToken)
    {
        var call = new DBusMethodCall(
            "org.freedesktop.DBus",
            "/org/freedesktop/DBus",
            "org.freedesktop.DBus",
            "NameHasOwner",
            [new DBusValue.Text(name)],
            DBusReplyKind.Boolean);
        var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
        if (result.IsFailure)
        {
            ResetSessionIfUnhealthy(session, result.Error);
            return false;
        }

        return result.Value is DBusValue.Flag flag && flag.Value;
    }

    private static BackgroundCapabilities EmptyCapabilities(
        bool trayAvailable = false,
        bool notificationsAvailable = false) =>
        new(
            PortalAvailable: false,
            PortalVersion: 0,
            BackgroundSupported: false,
            AutostartSupported: false,
            StatusSupported: false,
            TrayAvailable: trayAvailable,
            NotificationsAvailable: notificationsAvailable);

    private async ValueTask<Result<uint>> GetPortalVersionAsync(
        ILinuxDBusSession session,
        CancellationToken cancellationToken)
    {
        var call = new DBusMethodCall(
            PortalService,
            PortalPath,
            PropertiesInterface,
            "Get",
            [
                new DBusValue.Text(BackgroundInterface),
                new DBusValue.Text("version"),
            ],
            DBusReplyKind.VariantUnsigned);
        var result = await session.CallAsync(call, _timeout, cancellationToken).ConfigureAwait(false);
        if (result.IsFailure)
        {
            return Result<uint>.Failure(result.Error);
        }

        return result.Value is DBusValue.Unsigned number
            ? Result<uint>.Success(number.Value)
            : Result<uint>.Failure(new CoreError(
                CoreErrorCodes.DbusUnsupported,
                "The background portal version could not be read."));
    }

    private ILinuxDBusSession? GetSession()
    {
        lock (_sessionGate)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            if (_session is not null)
            {
                return _session;
            }

            try
            {
                _session = _sessionFactory();
            }
            catch (Exception exception) when (IsSessionFailure(exception))
            {
                _session = null;
            }

            return _session;
        }
    }

    private void ResetSessionIfUnhealthy(ILinuxDBusSession session, CoreError error)
    {
        if (error.Code is not (CoreErrorCodes.DbusUnavailable or CoreErrorCodes.DbusTimeout))
        {
            return;
        }

        lock (_sessionGate)
        {
            if (!ReferenceEquals(_session, session))
            {
                return;
            }

            _session = null;
        }

        session.Dispose();
    }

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
            or SocketException;

    private static Result<BackgroundRequestResult> ParseResponse(DBusValue body)
    {
        if (body is not DBusValue.Structure { Fields.Count: 2 } structure ||
            structure.Fields[0] is not DBusValue.Unsigned code ||
            structure.Fields[1] is not DBusValue.Dictionary results)
        {
            return Result<BackgroundRequestResult>.Failure(FailedError());
        }

        if (code.Value == 0)
        {
            var background = results.Entries.TryGetValue("background", out var backgroundValue) &&
                backgroundValue is DBusValue.Flag { Value: true };
            if (!background)
            {
                return Result<BackgroundRequestResult>.Failure(DeniedError());
            }

            var autostart = results.Entries.TryGetValue("autostart", out var autostartValue) &&
                autostartValue is DBusValue.Flag { Value: true };
            return Result<BackgroundRequestResult>.Success(new BackgroundRequestResult(true, autostart));
        }

        return code.Value == 1
            ? Result<BackgroundRequestResult>.Failure(DeniedError())
            : Result<BackgroundRequestResult>.Failure(FailedError());
    }

    private static bool IsValidHandleToken(string token)
    {
        if (token.Length is 0 or > 64)
        {
            return false;
        }

        foreach (var character in token)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static CoreError UnavailableError() =>
        new(CoreErrorCodes.DbusUnavailable, "The session bus is not available.");

    private static CoreError TimeoutError() =>
        new(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out.");

    private static CoreError FailedError() =>
        new(CoreErrorCodes.DbusFailed, "The D-Bus request failed.");

    private static CoreError DeniedError() =>
        new(CoreErrorCodes.BackgroundDenied, "The background request was denied.");

    private static CoreError InvalidRequestError() =>
        new(CoreErrorCodes.BackgroundInvalidRequest, "The background request is invalid.");
}
