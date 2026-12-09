// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public static class UnixSocket
{
    private const int SocketLevel = 1;
    private const int PassCredentialsOption = 16;
    private const int PeerCredentialsOption = 17;
    private const int CredentialsSize = 12;
    private const int MessageHeaderSize = 56;
    private const int IoVectorSize = 16;
    private const int ControlHeaderSize = 16;
    private const int RightsControl = 1;
    private const int CredentialsControl = 2;
    private const int MessageNoSignal = 0x4000;
    private const int MessageControlCloseOnExec = 0x40000000;
    private const int MessageTruncated = 0x20;
    private const int MessageControlTruncated = 0x8;
    private const int CredentialsControlSpace = 32;
    private const int MaximumDescriptors = 253;

    public static bool TryGetPeerCredentials(
        Socket socket,
        out UnixPeerCredentials credentials,
        out LinuxErrno error)
    {
        ArgumentNullException.ThrowIfNull(socket);

        credentials = default;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (!socket.Connected)
        {
            error = LinuxErrno.NotConnected;
            return false;
        }

        Span<byte> buffer = stackalloc byte[CredentialsSize];

        try
        {
            if (socket.GetRawSocketOption(SocketLevel, PeerCredentialsOption, buffer) < CredentialsSize)
            {
                error = LinuxErrno.InvalidArgument;
                return false;
            }
        }
        catch (SocketException exception)
        {
            error = (LinuxErrno)exception.NativeErrorCode;
            return false;
        }

        if (!TryReadPeerIdentity(buffer, out credentials))
        {
            error = LinuxErrno.ProtocolNotAvailable;
            return false;
        }

        return true;
    }

    public static bool TrySetPassCredentials(Socket socket, bool enabled, out LinuxErrno error)
    {
        ArgumentNullException.ThrowIfNull(socket);

        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        Span<byte> value = stackalloc byte[4];
        BitConverter.TryWriteBytes(value, enabled ? 1 : 0);

        try
        {
            socket.SetRawSocketOption(SocketLevel, PassCredentialsOption, value);
        }
        catch (SocketException exception)
        {
            error = (LinuxErrno)exception.NativeErrorCode;
            return false;
        }

        return true;
    }

    public static unsafe bool TrySend(
        Socket socket,
        ReadOnlySpan<byte> payload,
        ReadOnlySpan<int> descriptors,
        out int sent,
        out LinuxErrno error)
    {
        ArgumentNullException.ThrowIfNull(socket);

        sent = 0;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (!socket.Connected)
        {
            error = LinuxErrno.NotConnected;
            return false;
        }

        if (descriptors.Length > MaximumDescriptors)
        {
            error = LinuxErrno.InvalidArgument;
            return false;
        }

        if (payload.IsEmpty && !descriptors.IsEmpty && socket.SocketType == SocketType.Stream)
        {
            error = LinuxErrno.InvalidArgument;
            return false;
        }

        var controlSize = unchecked(ControlHeaderSize + (descriptors.Length * 4));
        ulong* controlWords = stackalloc ulong[descriptors.IsEmpty ? 1 : (controlSize + 7) / 8];
        byte* control = (byte*)controlWords;

        if (!descriptors.IsEmpty)
        {
            *(nuint*)control = (nuint)controlSize;
            *(int*)(control + 8) = SocketLevel;
            *(int*)(control + 12) = RightsControl;

            for (var index = 0; index < descriptors.Length; index++)
            {
                *(int*)(control + ControlHeaderSize + (index * 4)) = descriptors[index];
            }
        }

        ulong* headerWords = stackalloc ulong[MessageHeaderSize / 8];
        byte* header = (byte*)headerWords;
        new Span<byte>(header, MessageHeaderSize).Clear();

        ulong* vectorWords = stackalloc ulong[IoVectorSize / 8];
        byte* vector = (byte*)vectorWords;

        fixed (byte* payloadPointer = payload)
        {
            *(void**)vector = payloadPointer;
            *(nuint*)(vector + 8) = (nuint)payload.Length;
            *(void**)(header + 16) = vector;
            *(nuint*)(header + 24) = 1;
            *(void**)(header + 32) = descriptors.IsEmpty ? null : control;
            *(nuint*)(header + 40) = descriptors.IsEmpty ? 0 : (nuint)controlSize;

            var result = Interop.SendMsg((int)socket.Handle, header, MessageNoSignal);

            if (result < 0)
            {
                error = (LinuxErrno)Marshal.GetLastPInvokeError();
                return false;
            }

            sent = (int)result;
            return true;
        }
    }

    public static bool TryReceive(
        Socket socket,
        Span<byte> payload,
        Span<int> descriptors,
        out UnixMessage message,
        out LinuxErrno error)
    {
        return TryReceive(socket, payload, descriptors, out message, out _, out error);
    }

    public static unsafe bool TryReceive(
        Socket socket,
        Span<byte> payload,
        Span<int> descriptors,
        out UnixMessage message,
        out UnixPeerCredentials? credentials,
        out LinuxErrno error)
    {
        ArgumentNullException.ThrowIfNull(socket);

        message = default;
        credentials = null;
        error = LinuxErrno.None;

        if (!OperatingSystem.IsLinux())
        {
            error = LinuxErrno.FunctionNotImplemented;
            return false;
        }

        if (!socket.Connected)
        {
            error = LinuxErrno.NotConnected;
            return false;
        }

        if (descriptors.Length > MaximumDescriptors)
        {
            error = LinuxErrno.InvalidArgument;
            return false;
        }

        var rightsSize = descriptors.IsEmpty
            ? 0
            : ControlHeaderSize + (((descriptors.Length * 4) + 7) / 8 * 8);
        var controlSize = rightsSize + CredentialsControlSpace;
        ulong* controlWords = stackalloc ulong[(controlSize + 7) / 8];
        byte* control = (byte*)controlWords;
        new Span<byte>(control, controlSize).Clear();

        ulong* headerWords = stackalloc ulong[MessageHeaderSize / 8];
        byte* header = (byte*)headerWords;
        new Span<byte>(header, MessageHeaderSize).Clear();

        ulong* vectorWords = stackalloc ulong[IoVectorSize / 8];
        byte* vector = (byte*)vectorWords;

        var receivedFds = 0;

        fixed (byte* payloadPointer = payload)
        {
            *(void**)vector = payloadPointer;
            *(nuint*)(vector + 8) = (nuint)payload.Length;
            *(void**)(header + 16) = vector;
            *(nuint*)(header + 24) = 1;
            *(void**)(header + 32) = control;
            *(nuint*)(header + 40) = (nuint)controlSize;

            var result = Interop.RecvMsg((int)socket.Handle, header, MessageControlCloseOnExec);

            if (result < 0)
            {
                error = (LinuxErrno)Marshal.GetLastPInvokeError();
                return false;
            }

            var flags = *(int*)(header + 48);
            var controlLength = (int)*(nuint*)(header + 40);
            var truncated = (flags & MessageControlTruncated) != 0;
            var overflow = false;
            var parseLength = truncated ? controlSize : controlLength;
            var offset = 0;

            while (offset + ControlHeaderSize <= parseLength)
            {
                var rawLength = (int)*(nuint*)(control + offset);

                if (rawLength < ControlHeaderSize)
                {
                    break;
                }

                var remaining = parseLength - offset;
                var usableLength = rawLength < remaining ? rawLength : remaining;
                var level = *(int*)(control + offset + 8);
                var type = *(int*)(control + offset + 12);

                if (level == SocketLevel && type == RightsControl)
                {
                    var count = (usableLength - ControlHeaderSize) / 4;

                    if (truncated || count > descriptors.Length - receivedFds)
                    {
                        for (var index = 0; index < count; index++)
                        {
                            _ = Interop.Close(*(int*)(control + offset + ControlHeaderSize + (index * 4)));
                        }

                        overflow = !truncated;
                    }
                    else
                    {
                        for (var index = 0; index < count; index++)
                        {
                            descriptors[receivedFds] = *(int*)(control + offset + ControlHeaderSize + (index * 4));
                            receivedFds++;
                        }
                    }
                }
                else if (!truncated && level == SocketLevel && type == CredentialsControl &&
                    usableLength >= ControlHeaderSize + CredentialsSize)
                {
                    credentials = new UnixPeerCredentials(
                        *(int*)(control + offset + ControlHeaderSize),
                        *(uint*)(control + offset + ControlHeaderSize + 4),
                        *(uint*)(control + offset + ControlHeaderSize + 8));
                }

                if (rawLength > remaining)
                {
                    break;
                }

                offset += (rawLength + 7) & ~7;
            }

            if (truncated || overflow)
            {
                for (var index = 0; index < receivedFds; index++)
                {
                    _ = Interop.Close(descriptors[index]);
                    descriptors[index] = 0;
                }

                error = LinuxErrno.MessageTooLong;
                return false;
            }

            message = new UnixMessage((int)result, receivedFds, (flags & MessageTruncated) != 0);
            return true;
        }
    }

    internal static bool TryReadPeerIdentity(ReadOnlySpan<byte> buffer, out UnixPeerCredentials credentials)
    {
        credentials = new UnixPeerCredentials(
            MemoryMarshal.Read<int>(buffer),
            MemoryMarshal.Read<uint>(buffer[4..]),
            MemoryMarshal.Read<uint>(buffer[8..]));

        if (credentials.UserId == uint.MaxValue)
        {
            credentials = default;
            return false;
        }

        return true;
    }
}
