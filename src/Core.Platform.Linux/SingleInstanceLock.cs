// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Text;
using Core.Paths;
using Core.Primitives;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class SingleInstanceLock : ISingleInstance
{
    private const byte ActivationByte = 1;

    private const int MaxSocketPathBytes = 107;

    private static readonly TimeSpan ActivationTimeout = TimeSpan.FromSeconds(2);

    public const int MaxPayloadBytes = 65_536;

    private readonly string _socketPath;
    private Socket? _listener;
    private FileStream? _claim;
    private CancellationTokenSource? _lifetime;
    private int _disposed;

    private string ClaimPath => string.Concat(_socketPath, ".lock");

    private enum ActivationResult
    {
        Delivered,
        Stale,
        Failed,
    }

    public SingleInstanceLock(string socketPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(socketPath);

        if (socketPath.Contains('\0') || Encoding.UTF8.GetByteCount(socketPath) > MaxSocketPathBytes)
        {
            throw new ArgumentException(
                $"A Unix domain socket path must be at most {MaxSocketPathBytes} UTF-8 bytes and contain no NUL.",
                nameof(socketPath));
        }

        _socketPath = socketPath;
    }

    public event Action? ActivationRequested;

    public event Action<ReadOnlyMemory<byte>>? Activated;

    public string SocketPath => _socketPath;

    public static string DefaultSocketPath(string applicationName)
    {
        ArgumentNullException.ThrowIfNull(applicationName);

        var validated = PathComponent.Validate(applicationName);
        if (validated.TryGetError(out var error))
        {
            throw new ArgumentException(error.Message, nameof(applicationName));
        }

        var user = PathComponent.Validate(Environment.UserName).ValueOr("user");
        var runtimeDirectory = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");

        if (!string.IsNullOrEmpty(runtimeDirectory) && !Path.IsPathRooted(runtimeDirectory))
        {
            throw new ArgumentException("XDG_RUNTIME_DIR must be an absolute path.", nameof(applicationName));
        }

        var directory = string.IsNullOrEmpty(runtimeDirectory)
            ? Path.Combine(Path.GetTempPath(), $"core-{user}")
            : runtimeDirectory;

        var path = Path.Combine(directory, SingleInstanceSocketName.For("core", validated.Value, user));

        if (Encoding.UTF8.GetByteCount(path) > MaxSocketPathBytes)
        {
            throw new ArgumentException(
                $"The socket path for '{validated.Value}' exceeds {MaxSocketPathBytes} UTF-8 bytes; use an explicit path.",
                nameof(applicationName));
        }

        return path;
    }

    public bool TryAcquire() => TryAcquire(ReadOnlySpan<byte>.Empty);

    public bool TryAcquire(ReadOnlySpan<byte> payload)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        if (_listener is not null)
        {
            return true;
        }

        if (payload.Length > MaxPayloadBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(payload),
                payload.Length,
                $"The activation payload must be at most {MaxPayloadBytes} bytes.");
        }

        var activation = TryActivateRunningInstance(payload);

        if (activation != ActivationResult.Stale)
        {
            return false;
        }

        CreateOwnerOnlyDirectory();

        FileStream claim;

        try
        {
            claim = new FileStream(
                ClaimPath,
                new FileStreamOptions
                {
                    Mode = FileMode.OpenOrCreate,
                    Access = FileAccess.ReadWrite,
                    Share = FileShare.None,
                    UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
                });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _ = TryActivateRunningInstance(payload);
            return false;
        }

        if (File.Exists(_socketPath))
        {
            TryDeleteStale();
        }

        var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

        try
        {
            listener.Bind(new UnixDomainSocketEndPoint(_socketPath));
        }
        catch (SocketException)
        {
            listener.Dispose();
            claim.Dispose();
            _ = TryActivateRunningInstance(payload);
            return false;
        }

        StartListener(listener, _socketPath, claim);
        _listener = listener;
        _claim = claim;

        _lifetime = new CancellationTokenSource();
        _ = AcceptLoopAsync(listener, _lifetime.Token);
        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        if (_listener is not null)
        {
            _lifetime?.Cancel();
            _lifetime?.Dispose();
            _listener.Dispose();

            try
            {
                File.Delete(_socketPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        _claim?.Dispose();
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "A failure between bind and listen is an OS fault that cannot be provoked deterministically; the successful listener path is covered.")]
    private static void StartListener(Socket listener, string socketPath, FileStream claim)
    {
        try
        {
            File.SetUnixFileMode(socketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            listener.Listen(1);
        }
        catch
        {
            listener.Dispose();
            claim.Dispose();

            try
            {
                File.Delete(socketPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "The best-effort delete failure depends on the parent directory's permissions; the successful stale replacement is covered.")]
    private void TryDeleteStale()
    {
        try
        {
            File.Delete(_socketPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void CreateOwnerOnlyDirectory()
    {
        if (Path.GetDirectoryName(_socketPath) is not { Length: > 0 } directory)
        {
            return;
        }

        if (Directory.Exists(directory))
        {
            if (LinuxFileSystem.TryStat(directory, out var status) &&
                status.Type == LinuxFileType.Directory)
            {
                if (status.OwnerUserId != Interop.GetEuid())
                {
                    throw new IOException("The single-instance runtime directory is owned by another user.");
                }

                if ((status.Mode & 0x3F) != 0)
                {
                    throw new IOException("The single-instance runtime directory is not owner-only (0700).");
                }
            }

            return;
        }

        Directory.CreateDirectory(directory);

        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "The transient EMFILE/ENOBUFS arm cannot be provoked deterministically; the refused/stale and delivered paths are covered.")]
    private ActivationResult TryActivateRunningInstance(ReadOnlySpan<byte> payload)
    {
        if (!File.Exists(_socketPath))
        {
            return ActivationResult.Stale;
        }

        try
        {
            using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            client.Connect(new UnixDomainSocketEndPoint(_socketPath));

            var frame = new byte[1 + payload.Length];
            frame[0] = ActivationByte;
            payload.CopyTo(frame.AsSpan(1));

            var sent = 0;
            while (sent < frame.Length)
            {
                sent += client.Send(frame.AsSpan(sent), SocketFlags.None);
            }

            return ActivationResult.Delivered;
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionRefused)
        {
            return ActivationResult.Stale;
        }
        catch (Exception exception) when (exception is SocketException or IOException)
        {
            return ActivationResult.Failed;
        }
    }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "The listener-death versus per-connection-reset distinction depends on kernel timing; the integration tests cover activation and a direct listener close.")]
    private async Task AcceptLoopAsync(Socket listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var activated = false;
            ReadOnlyMemory<byte> payload = ReadOnlyMemory<byte>.Empty;

            try
            {
                using var connection = await listener.AcceptAsync(cancellationToken).ConfigureAwait(false);

                if (!HasSameUser(connection))
                {
                    continue;
                }

                using var connectionTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                connectionTimeout.CancelAfter(ActivationTimeout);

                var kind = new byte[1];
                var read = await connection
                    .ReceiveAsync(kind, SocketFlags.None, connectionTimeout.Token)
                    .ConfigureAwait(false);

                if (read == 1 && kind[0] == ActivationByte)
                {
                    activated = true;
                    payload = await ReadPayloadAsync(connection, connectionTimeout.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                continue;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested || listener.SafeHandle.IsClosed)
                {
                    return;
                }

                continue;
            }

            if (!activated)
            {
                continue;
            }

            try
            {
                Activated?.Invoke(payload);
            }
            catch
            {
            }

            try
            {
                ActivationRequested?.Invoke();
            }
            catch
            {
            }
        }
    }

    private static bool HasSameUser(Socket connection)
    {
        return UnixSocket.TryGetPeerCredentials(connection, out var peer, out _) &&
            peer.UserId == Interop.GetEuid();
    }

    private static async Task<ReadOnlyMemory<byte>> ReadPayloadAsync(Socket connection, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        using var payload = new MemoryStream();

        while (payload.Length < MaxPayloadBytes)
        {
            var remaining = (int)Math.Min(buffer.Length, MaxPayloadBytes - payload.Length);
            var read = await connection
                .ReceiveAsync(buffer.AsMemory(0, remaining), SocketFlags.None, cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            payload.Write(buffer, 0, read);
        }

        return payload.ToArray();
    }
}
