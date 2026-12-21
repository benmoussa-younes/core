// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using System.Text;
using Core.Results;
using Tmds.DBus.Protocol;

namespace Core.Platform.Linux;

internal sealed class TmdsDBusSession : ILinuxDBusSession
{
    private readonly string _address;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DBusConnection? _connection;
    private int _disposed;

    internal TmdsDBusSession(string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        _address = address;
    }

    internal static ILinuxDBusSession? TryCreate()
    {
        try
        {
            var address = DBusAddress.Session;
            return string.IsNullOrWhiteSpace(address) ? null : new TmdsDBusSession(address);
        }
        catch (Exception exception) when (IsEnvironmentFailure(exception))
        {
            return null;
        }
    }

    public async ValueTask<Result<string>> GetUniqueNameAsync(
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return Unavailable();
        }

        try
        {
            var connection = await GetConnectionAsync(timeout, cancellationToken).ConfigureAwait(false);
            var name = connection.UniqueName;
            return string.IsNullOrWhiteSpace(name)
                ? Unavailable()
                : Result<string>.Success(name);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetConnection();
            return Result<string>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (IsConnectionFailure(exception))
            {
                ResetConnection();
            }

            return Result<string>.Failure(MapException(exception));
        }
    }

    public async ValueTask<Result<DBusValue>> CallAsync(
        DBusMethodCall call,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<DBusValue>.Failure(UnavailableError());
        }

        try
        {
            var connection = await GetConnectionAsync(timeout, cancellationToken).ConfigureAwait(false);
            var message = CreateCallMessage(connection, call);
            if (call.ReplyKind == DBusReplyKind.None)
            {
                await connection
                    .CallMethodAsync(message)
                    .WaitAsync(timeout, cancellationToken)
                    .ConfigureAwait(false);
                return Result<DBusValue>.Success(new DBusValue.Empty());
            }

            var reply = await connection
                .CallMethodAsync(
                    message,
                    (replyMessage, state) => ReadValue(replyMessage, (DBusReplyKind)state!),
                    call.ReplyKind)
                .WaitAsync(timeout, cancellationToken)
                .ConfigureAwait(false);
            return Result<DBusValue>.Success(reply);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetConnection();
            return Result<DBusValue>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (IsConnectionFailure(exception))
            {
                ResetConnection();
            }

            return Result<DBusValue>.Failure(MapException(exception));
        }
    }

    public async ValueTask<Result<IDisposable>> SubscribeAsync(
        DBusMatchRule rule,
        Action<DBusValue> handler,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(handler);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return Result<IDisposable>.Failure(UnavailableError());
        }

        try
        {
            var connection = await GetConnectionAsync(timeout, cancellationToken).ConfigureAwait(false);
            var match = new MatchRule
            {
                Type = MessageType.Signal,
                Sender = rule.Sender,
                Path = rule.Path,
                Interface = rule.Interface,
                Member = rule.Member,
            };
            var subscription = await connection
                .AddMatchAsync(
                    match,
                    (message, state) => ReadValue(message, (DBusReplyKind)state!),
                    notification =>
                    {
                        if (notification.IsCompletion)
                        {
                            return;
                        }

                        try
                        {
                            handler(notification.Value);
                        }
                        catch (Exception)
                        {
                        }
                    },
                    emitOnCapturedContext: false,
                    flags: ObserverFlags.None,
                    state: rule.ReplyKind)
                .AsTask()
                .WaitAsync(timeout, cancellationToken)
                .ConfigureAwait(false);
            return Result<IDisposable>.Success(subscription);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            ResetConnection();
            return Result<IDisposable>.Failure(TimeoutError());
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (IsConnectionFailure(exception))
            {
                ResetConnection();
            }

            return Result<IDisposable>.Failure(MapException(exception));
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
            _connection?.Dispose();
            _connection = null;
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private async Task<DBusConnection> GetConnectionAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (_connection is { } existing && Volatile.Read(ref _disposed) == 0)
        {
            return existing;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

            if (_connection is { } connected)
            {
                return connected;
            }

            var connection = new DBusConnection(_address);
            try
            {
                await connection
                    .ConnectAsync()
                    .AsTask()
                    .WaitAsync(timeout, cancellationToken)
                    .ConfigureAwait(false);
                _connection = connection;
                return connection;
            }
            catch (Exception)
            {
                connection.Dispose();
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static MessageBuffer CreateCallMessage(DBusConnection connection, DBusMethodCall call)
    {
        var writer = connection.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(
                call.Destination,
                call.Path,
                call.Interface,
                call.Member,
                SignatureOf(call.Arguments),
                MessageFlags.None);
            foreach (var argument in call.Arguments)
            {
                WriteArgument(ref writer, argument);
            }

            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private static string SignatureOf(IReadOnlyList<DBusValue> arguments)
    {
        var builder = new StringBuilder();
        foreach (var argument in arguments)
        {
            builder.Append(argument switch
            {
                DBusValue.Text => "s",
                DBusValue.Flag => "b",
                DBusValue.Unsigned => "u",
                DBusValue.Signed => "i",
                DBusValue.Path => "o",
                DBusValue.TextArray => "as",
                DBusValue.Dictionary => "a{sv}",
                _ => "v",
            });
        }

        return builder.ToString();
    }

    private static void WriteArgument(ref MessageWriter writer, DBusValue argument)
    {
        switch (argument)
        {
            case DBusValue.Text text:
                writer.WriteString(text.Value);
                return;
            case DBusValue.Flag flag:
                writer.WriteBool(flag.Value);
                return;
            case DBusValue.Unsigned number:
                writer.WriteUInt32(number.Value);
                return;
            case DBusValue.Signed number:
                writer.WriteInt32(number.Value);
                return;
            case DBusValue.Path path:
                writer.WriteObjectPath(path.Value);
                return;
            case DBusValue.TextArray array:
                writer.WriteArray(array.Values);
                return;
            case DBusValue.Dictionary dictionary:
                var entries = new KeyValuePair<string, VariantValue>[dictionary.Entries.Count];
                var index = 0;
                foreach (var pair in dictionary.Entries)
                {
                    entries[index++] = new KeyValuePair<string, VariantValue>(pair.Key, ToVariantValue(pair.Value));
                }

                writer.WriteDictionary(entries);
                return;
            default:
                throw new ArgumentException("Unsupported D-Bus argument type.", nameof(argument));
        }
    }

    private static VariantValue ToVariantValue(DBusValue value) => value switch
    {
        DBusValue.Text text => VariantValue.String(text.Value),
        DBusValue.Flag flag => VariantValue.Bool(flag.Value),
        DBusValue.Unsigned number => VariantValue.UInt32(number.Value),
        DBusValue.Signed number => VariantValue.Int32(number.Value),
        _ => VariantValue.String(string.Empty),
    };

    private static DBusValue ReadValue(Message message, DBusReplyKind kind)
    {
        var reader = message.GetBodyReader();
        return kind switch
        {
            DBusReplyKind.Boolean => new DBusValue.Flag(reader.ReadBool()),
            DBusReplyKind.Unsigned => new DBusValue.Unsigned(reader.ReadUInt32()),
            DBusReplyKind.Path => new DBusValue.Path(reader.ReadObjectPathAsString()),
            DBusReplyKind.VariantUnsigned => ReadVariantUnsigned(ref reader),
            DBusReplyKind.RequestResponse => ReadRequestResponse(ref reader),
            DBusReplyKind.ActionInvoked => new DBusValue.Structure(
                [new DBusValue.Unsigned(reader.ReadUInt32()), new DBusValue.Text(reader.ReadString())]),
            DBusReplyKind.NotificationClosed => new DBusValue.Structure(
                [new DBusValue.Unsigned(reader.ReadUInt32()), new DBusValue.Unsigned(reader.ReadUInt32())]),
            _ => new DBusValue.Empty(),
        };
    }

    private static DBusValue ReadVariantUnsigned(ref Reader reader)
    {
        var value = reader.ReadVariantValue();
        return value.Type == VariantValueType.UInt32
            ? new DBusValue.Unsigned(value.GetUInt32())
            : new DBusValue.Empty();
    }

    private static DBusValue.Structure ReadRequestResponse(ref Reader reader)
    {
        var code = reader.ReadUInt32();
        var dictionary = reader.ReadDictionaryOfStringToVariantValue();
        var entries = new Dictionary<string, DBusValue>(dictionary.Count, StringComparer.Ordinal);
        foreach (var pair in dictionary)
        {
            entries[pair.Key] = FromVariantValue(pair.Value);
        }

        return new DBusValue.Structure(
            [new DBusValue.Unsigned(code), new DBusValue.Dictionary(entries)]);
    }

    private static DBusValue FromVariantValue(VariantValue value) => value.Type switch
    {
        VariantValueType.Bool => new DBusValue.Flag(value.GetBool()),
        VariantValueType.String => new DBusValue.Text(value.GetString()),
        VariantValueType.UInt32 => new DBusValue.Unsigned(value.GetUInt32()),
        VariantValueType.Int32 => new DBusValue.Signed(value.GetInt32()),
        _ => new DBusValue.Empty(),
    };

    private static bool IsExpected(Exception exception) =>
        exception is DBusExceptionBase
            or IOException
            or SocketException
            or TimeoutException
            or InvalidOperationException
            or ObjectDisposedException
            or ArgumentException
            or FormatException
            or NotSupportedException
            or PlatformNotSupportedException;

    private static bool IsEnvironmentFailure(Exception exception) =>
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
            or DBusExceptionBase;

    private static bool IsConnectionFailure(Exception exception) =>
        exception is DBusConnectFailedException
            or DBusConnectionClosedException
            or DBusConnectionException
            or DBusOwnerChangedException
            or IOException
            or SocketException
            or ObjectDisposedException
            or InvalidOperationException
            or ArgumentException
            or FormatException
            or NotSupportedException
            or PlatformNotSupportedException
            or TimeoutException;

    internal static CoreError MapException(Exception exception) => exception switch
    {
        DBusErrorReplyException reply when IsUnsupported(reply.ErrorName) =>
            new CoreError(CoreErrorCodes.DbusUnsupported, "The D-Bus service does not support the requested method."),
        DBusErrorReplyException reply when IsUnavailable(reply.ErrorName) =>
            new CoreError(CoreErrorCodes.DbusUnavailable, "The D-Bus service is not available."),
        DBusErrorReplyException reply when IsTimeout(reply.ErrorName) =>
            new CoreError(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out."),
        DBusErrorReplyException =>
            new CoreError(CoreErrorCodes.DbusFailed, "The D-Bus service rejected the request."),
        TimeoutException =>
            new CoreError(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out."),
        DBusConnectFailedException or DBusConnectionClosedException or DBusConnectionException
            or DBusOwnerChangedException
            or IOException or SocketException or ObjectDisposedException or InvalidOperationException
            or ArgumentException or FormatException or NotSupportedException or PlatformNotSupportedException =>
            new CoreError(CoreErrorCodes.DbusUnavailable, "The session bus is not available."),
        _ => new CoreError(CoreErrorCodes.DbusFailed, "The D-Bus request failed."),
    };

    private static bool IsUnsupported(string errorName) =>
        errorName is "org.freedesktop.DBus.Error.UnknownMethod"
            or "org.freedesktop.DBus.Error.UnknownInterface"
            or "org.freedesktop.DBus.Error.UnknownProperty"
            or "org.freedesktop.DBus.Error.UnknownObject"
            or "org.freedesktop.DBus.Error.InvalidArgs"
            or "org.freedesktop.DBus.Error.NotSupported"
            or "org.freedesktop.DBus.Error.PropertyReadOnly";

    private static bool IsUnavailable(string errorName) =>
        errorName is "org.freedesktop.DBus.Error.ServiceUnknown"
            or "org.freedesktop.DBus.Error.ServiceNotActivatable"
            or "org.freedesktop.DBus.Error.NameHasNoOwner"
            or "org.freedesktop.DBus.Error.NoReply"
            or "org.freedesktop.DBus.Error.NoServer"
            or "org.freedesktop.DBus.Error.Disconnected"
            or "org.freedesktop.DBus.Error.Spawn.ChildExited"
            or "org.freedesktop.DBus.Error.Spawn.Failed";

    private static bool IsTimeout(string errorName) =>
        errorName is "org.freedesktop.DBus.Error.Timeout"
            or "org.freedesktop.DBus.Error.TimedOut";

    private void ResetConnection()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        _gate.Wait();
        try
        {
            _connection?.Dispose();
            _connection = null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static Result<string> Unavailable() =>
        Result<string>.Failure(UnavailableError());

    private static CoreError UnavailableError() =>
        new(CoreErrorCodes.DbusUnavailable, "The session bus is not available.");

    private static CoreError TimeoutError() =>
        new(CoreErrorCodes.DbusTimeout, "The D-Bus request timed out.");
}
