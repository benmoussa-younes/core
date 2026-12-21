// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Notifications;
using Core.Results;

namespace Core.Platform.Linux.Tests;

public sealed class SessionBusNotifierTests
{
    [Fact]
    public async Task A_notification_includes_the_default_action_and_product_actions()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(7)),
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var result = await notifier.NotifyAsync(
            "Title",
            "Body",
            [new NotificationAction("disconnect", "Disconnect")],
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        var call = Assert.Single(session.Calls);
        Assert.Equal("org.freedesktop.Notifications", call.Destination);
        Assert.Equal("/org/freedesktop/Notifications", call.Path);
        Assert.Equal("org.freedesktop.Notifications", call.Interface);
        Assert.Equal("Notify", call.Member);
        Assert.Equal("Core Test", Assert.IsType<DBusValue.Text>(call.Arguments[0]).Value);
        Assert.Equal(0u, Assert.IsType<DBusValue.Unsigned>(call.Arguments[1]).Value);
        Assert.Equal(string.Empty, Assert.IsType<DBusValue.Text>(call.Arguments[2]).Value);
        Assert.Equal("Title", Assert.IsType<DBusValue.Text>(call.Arguments[3]).Value);
        Assert.Equal("Body", Assert.IsType<DBusValue.Text>(call.Arguments[4]).Value);
        Assert.Equal(
            ["default", "Open", "disconnect", "Disconnect"],
            Assert.IsType<DBusValue.TextArray>(call.Arguments[5]).Values);
        Assert.Empty(Assert.IsType<DBusValue.Dictionary>(call.Arguments[6]).Entries);
        Assert.Equal(-1, Assert.IsType<DBusValue.Signed>(call.Arguments[7]).Value);
        Assert.Contains(session.Rules, rule => rule.Member == "ActionInvoked");
        Assert.Contains(session.Rules, rule => rule.Member == "NotificationClosed");
    }

    [Fact]
    public async Task An_action_click_raises_the_action_event_and_close_is_safe()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(7)),
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);
        var events = new List<NotificationActionEvent>();
        notifier.ActionInvoked += events.Add;

        var result = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);

        session.Emit(
            "org.freedesktop.Notifications",
            "ActionInvoked",
            new DBusValue.Structure([new DBusValue.Unsigned(7), new DBusValue.Text("disconnect")]));
        session.Emit(
            "org.freedesktop.Notifications",
            "ActionInvoked",
            new DBusValue.Structure([new DBusValue.Unsigned(7), new DBusValue.Text("default")]));
        session.Emit(
            "org.freedesktop.Notifications",
            "NotificationClosed",
            new DBusValue.Structure([new DBusValue.Unsigned(7), new DBusValue.Unsigned(2)]));

        Assert.Equal(
            [new NotificationActionEvent(7, "disconnect"), new NotificationActionEvent(7, "default")],
            events);
    }

    [Fact]
    public async Task A_plain_notification_still_works_and_swallows_unavailability()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
        };
        using var available = new SessionBusNotifier("Core Test", () => session);
        ISystemNotifier plain = available;
        await plain.NotifyAsync("Title", "Body", TestContext.Current.CancellationToken);
        Assert.Single(session.Calls);

        using var unavailable = new SessionBusNotifier("Core Test", () => null);
        await unavailable.NotifyAsync("Title", "Body", TestContext.Current.CancellationToken);
        var result = await unavailable.NotifyAsync(
            "Title",
            "Body",
            [],
            TestContext.Current.CancellationToken);
        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, result.Error.Code);
    }

    [Fact]
    public async Task Disposing_the_notifier_disposes_the_session_and_subscriptions()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
        };
        var notifier = new SessionBusNotifier("Core Test", () => session);
        var events = new List<NotificationActionEvent>();
        notifier.ActionInvoked += events.Add;

        Assert.True((await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken)).IsSuccess);
        notifier.Dispose();

        Assert.True(session.Disposed);
        Assert.Equal(2, session.DisposedSubscriptions);
        Assert.Equal(0, session.ActiveSubscriptions);
        session.Emit(
            "org.freedesktop.Notifications",
            "ActionInvoked",
            new DBusValue.Structure([new DBusValue.Unsigned(1), new DBusValue.Text("default")]));
        Assert.Empty(events);
        notifier.Dispose();
        Assert.Equal(2, session.DisposedSubscriptions);
    }

    [Fact]
    public async Task A_product_supplied_default_action_is_not_duplicated()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var result = await notifier.NotifyAsync(
            "Title",
            "Body",
            [
                new NotificationAction(NotificationAction.DefaultId, "Reveal"),
                new NotificationAction("disconnect", "Disconnect"),
            ],
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var actions = Assert.IsType<DBusValue.TextArray>(session.Calls[0].Arguments[5]).Values;
        Assert.Equal(["default", "Reveal", "disconnect", "Disconnect"], actions);
    }

    [Fact]
    public async Task Invalid_actions_are_rejected_and_send_failures_are_returned()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusUnavailable, "no bus")),
        };
        var notifier = new SessionBusNotifier("Core Test", () => session);

        await Assert.ThrowsAsync<ArgumentNullException>(() => notifier.NotifyAsync(
            "Title",
            "Body",
            null!,
            TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => notifier.NotifyAsync(
            "Title",
            "Body",
            [new NotificationAction(string.Empty, "Empty")],
            TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => notifier.NotifyAsync(
            "Title",
            "Body",
            [null!],
            TestContext.Current.CancellationToken).AsTask());

        var result = await notifier.NotifyAsync(
            "Title",
            "Body",
            [new NotificationAction("disconnect", "Disconnect")],
            TestContext.Current.CancellationToken);
        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, result.Error.Code);
        Assert.Equal(2, session.ActiveSubscriptions);
        notifier.Dispose();
        Assert.Equal(0, session.ActiveSubscriptions);
        Assert.Equal(2, session.DisposedSubscriptions);
    }

    [Fact]
    public async Task A_failed_subscription_cleans_up_the_earlier_subscription()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
            SubscribeFailure = rule => rule.Member == "NotificationClosed"
                ? new CoreError(CoreErrorCodes.DbusUnavailable, "no closed signal")
                : null,
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var failed = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);

        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, failed.Error.Code);
        Assert.Equal(1, session.DisposedSubscriptions);
        Assert.Empty(session.Calls);

        session.SubscribeFailure = null;
        var retry = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(retry.IsSuccess);
        Assert.Single(session.Calls);
    }

    [Fact]
    public void Linux_host_services_expose_the_background_port_and_session_bus_notifier()
    {
        using var services = new LinuxCoreHostServices();

        Assert.NotNull(services.Background);
        using var notifier = Assert.IsAssignableFrom<IDisposable>(services.CreateNotifier("Core Test"));
        Assert.IsAssignableFrom<IActionableNotifier>(notifier);
        Assert.IsNotType<NotifySendNotifier>(notifier);
    }
}
