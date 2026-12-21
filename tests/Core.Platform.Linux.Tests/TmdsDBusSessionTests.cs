// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;
using Tmds.DBus.Protocol;

namespace Core.Platform.Linux.Tests;

public sealed class TmdsDBusSessionTests
{
    [Fact]
    public void Dbus_error_names_map_to_expected_core_errors()
    {
        Assert.Equal(
            CoreErrorCodes.DbusUnsupported,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.UnknownMethod",
                "unknown")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnavailable,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.ServiceUnknown",
                "missing")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnavailable,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.NameHasNoOwner",
                "missing")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusFailed,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.Failed",
                "failed")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnsupported,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.InvalidArgs",
                "invalid")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnsupported,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.UnknownObject",
                "unknown")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnavailable,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.Disconnected",
                "gone")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusTimeout,
            TmdsDBusSession.MapException(new DBusErrorReplyException(
                "org.freedesktop.DBus.Error.Timeout",
                "slow")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnavailable,
            TmdsDBusSession.MapException(new IOException("closed")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusUnavailable,
            TmdsDBusSession.MapException(new FormatException("bad address")).Code);
        Assert.Equal(
            CoreErrorCodes.DbusTimeout,
            TmdsDBusSession.MapException(new TimeoutException("slow")).Code);
    }
}
