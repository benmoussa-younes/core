// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Notifications;
using Core.Results;

namespace Core.Platform.Linux.Tests;

public sealed class SessionBusNotifierTests
{
    private static void AssertSafeText(string value, int maximumLength)
    {
        Assert.InRange(value.Length, 1, maximumLength);
        Assert.DoesNotContain(value, character =>
            char.IsControl(character) ||
            character is '\u2028' or '\u2029' ||
            character is >= '\u202A' and <= '\u202E' ||
            character is >= '\u2066' and <= '\u2069');
    }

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
        Assert.Equal(7u, result.Value);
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
    public async Task The_notification_id_replace_and_close_are_exposed()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => call.Member switch
            {
                "Notify" => Result<DBusValue>.Success(new DBusValue.Unsigned(42)),
                "CloseNotification" => Result<DBusValue>.Success(new DBusValue.Empty()),
                _ => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "unexpected")),
            },
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var first = await notifier.NotifyAsync(
            "Title",
            "Body",
            [new NotificationAction("disconnect", "Disconnect")],
            TestContext.Current.CancellationToken);
        var replaced = await notifier.NotifyAsync(
            new NotificationRequest("Title", "Updated", [new NotificationAction("open", "Open")], ReplaceId: 42),
            TestContext.Current.CancellationToken);
        var closed = await notifier.CloseNotificationAsync(42, TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.Equal(42u, first.Value);
        Assert.True(replaced.IsSuccess);
        Assert.Equal(42u, replaced.Value);
        Assert.True(closed.IsSuccess);
        var notifyCalls = session.Calls.Where(call => call.Member == "Notify").ToArray();
        Assert.Equal(2, notifyCalls.Length);
        Assert.Equal(0u, Assert.IsType<DBusValue.Unsigned>(notifyCalls[0].Arguments[1]).Value);
        Assert.Equal(42u, Assert.IsType<DBusValue.Unsigned>(notifyCalls[1].Arguments[1]).Value);
        var closeCall = Assert.Single(session.Calls, call => call.Member == "CloseNotification");
        Assert.Equal("org.freedesktop.Notifications", closeCall.Interface);
        Assert.Equal(42u, Assert.IsType<DBusValue.Unsigned>(Assert.Single(closeCall.Arguments)).Value);
    }

    [Fact]
    public async Task Notification_closed_is_raised_and_availability_uses_name_has_owner()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call => call.Member switch
        {
            "NameHasOwner" => Result<DBusValue>.Success(new DBusValue.Flag(
                ((DBusValue.Text)call.Arguments[0]).Value == "org.freedesktop.Notifications")),
            "Notify" => Result<DBusValue>.Success(new DBusValue.Unsigned(7)),
            _ => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "unexpected")),
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);
        var closed = new List<NotificationClosedEvent>();
        notifier.NotificationClosed += closed.Add;

        var available = await notifier.IsAvailableAsync(TestContext.Current.CancellationToken);
        var sent = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        session.Emit(
            "org.freedesktop.Notifications",
            "NotificationClosed",
            new DBusValue.Structure([new DBusValue.Unsigned(7), new DBusValue.Unsigned(2)]));
        session.Emit("org.freedesktop.Notifications", "NotificationClosed", new DBusValue.Text("malformed"));

        Assert.True(available.IsSuccess);
        Assert.True(available.Value);
        Assert.True(sent.IsSuccess);
        var ownerCall = Assert.Single(session.Calls, call => call.Member == "NameHasOwner");
        Assert.Equal("org.freedesktop.Notifications", Assert.IsType<DBusValue.Text>(ownerCall.Arguments[0]).Value);
        Assert.Equal([new NotificationClosedEvent(7, 2)], closed);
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
        session.Emit("org.freedesktop.Notifications", "ActionInvoked", new DBusValue.Text("malformed"));
        session.Emit(
            "org.freedesktop.Notifications",
            "ActionInvoked",
            new DBusValue.Structure([new DBusValue.Unsigned(7), new DBusValue.Text("ok")]));
        session.Emit(
            "org.freedesktop.Notifications",
            "NotificationClosed",
            new DBusValue.Structure([new DBusValue.Unsigned(7)]));

        Assert.Equal(
            [
                new NotificationActionEvent(7, "disconnect"),
                new NotificationActionEvent(7, "default"),
                new NotificationActionEvent(7, "ok"),
            ],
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
    public async Task A_broken_session_factory_and_malformed_reply_degrade_to_results()
    {
        using var broken = new SessionBusNotifier("Core Test", () => throw new FormatException("bad address"));
        await broken.NotifyAsync("Title", "Body", TestContext.Current.CancellationToken);
        var brokenResult = await broken.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(brokenResult.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, brokenResult.Error.Code);

        var malformedSession = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var malformed = new SessionBusNotifier("Core Test", () => malformedSession);
        var malformedResult = await malformed.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(malformedResult.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, malformedResult.Error.Code);
        Assert.Equal(2, malformedSession.ActiveSubscriptions);
    }

    [Fact]
    public async Task A_failed_session_is_disposed_and_replaced_on_notification_retry()
    {
        var first = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusUnavailable, "gone")),
        };
        var second = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(7)),
        };
        var queue = new Queue<FakeDBusSession>([first, second]);
        var created = 0;
        using var notifier = new SessionBusNotifier("Core Test", () =>
        {
            created++;
            return queue.Count > 0 ? queue.Dequeue() : null;
        });

        var failed = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, failed.Error.Code);
        Assert.True(first.Disposed);
        Assert.Equal(0, first.ActiveSubscriptions);

        var retried = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(retried.IsSuccess);
        Assert.Equal(2, created);
        Assert.Single(second.Calls, call => call.Member == "Notify");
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
        Assert.True(session.Disposed);
        Assert.Equal(0, session.ActiveSubscriptions);
        Assert.Equal(2, session.DisposedSubscriptions);
        notifier.Dispose();
        Assert.Equal(2, session.DisposedSubscriptions);
    }

    [Fact]
    public async Task A_failed_subscription_cleans_up_the_earlier_subscription()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
            SubscribeFailure = rule => rule.Member == "NotificationClosed"
                ? new CoreError(CoreErrorCodes.DbusFailed, "no closed signal")
                : null,
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var failed = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);

        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, failed.Error.Code);
        Assert.Equal(1, session.DisposedSubscriptions);
        Assert.Equal(0, session.ActiveSubscriptions);
        Assert.Empty(session.Calls);

        session.SubscribeFailure = null;
        var retry = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(retry.IsSuccess);
        Assert.Single(session.Calls);
    }

    [Fact]
    public async Task A_notification_timeout_resets_the_session_and_returns_dbus_timeout()
    {
        var first = new FakeDBusSession
        {
            AsyncCallHandler = async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return Result<DBusValue>.Success(new DBusValue.Unsigned(1));
            },
        };
        var second = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(new DBusValue.Unsigned(2)),
        };
        var queue = new Queue<FakeDBusSession>([first, second]);
        var created = 0;
        using var notifier = new SessionBusNotifier(
            "Core Test",
            () =>
            {
                created++;
                return queue.Count > 0 ? queue.Dequeue() : null;
            },
            TimeSpan.FromMilliseconds(40));

        var timedOut = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);

        Assert.True(timedOut.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, timedOut.Error.Code);
        Assert.True(first.Disposed);
        Assert.Equal(0, first.ActiveSubscriptions);
        Assert.Equal(2, first.DisposedSubscriptions);

        var retried = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(retried.IsSuccess);
        Assert.Equal(2u, retried.Value);
        Assert.Equal(2, created);
        Assert.Single(second.Calls, call => call.Member == "Notify");
    }

    [Fact]
    public async Task A_cancelled_notification_propagates_operation_cancelled_without_resetting_the_session()
    {
        var session = new FakeDBusSession
        {
            AsyncCallHandler = async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return Result<DBusValue>.Success(new DBusValue.Unsigned(1));
            },
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => notifier.NotifyAsync(
            "Title",
            "Body",
            [],
            cancellation.Token).AsTask());

        Assert.False(session.Disposed);
        Assert.Equal(2, session.ActiveSubscriptions);

        session.AsyncCallHandler = null;
        session.CallHandler = _ => Result<DBusValue>.Success(new DBusValue.Unsigned(3));
        var retried = await notifier.NotifyAsync("Title", "Body", [], TestContext.Current.CancellationToken);
        Assert.True(retried.IsSuccess);
        Assert.Equal(3u, retried.Value);
        Assert.Equal(2, session.Calls.Count(call => call.Member == "Notify"));
    }

    [Fact]
    public async Task Notification_fields_are_single_line_sanitized_and_bounded()
    {
        var session = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
        };
        using var notifier = new SessionBusNotifier(
            string.Concat("Core\nTest\u202E", new string('a', 150)),
            () => session);

        var result = await notifier.NotifyAsync(
            new NotificationRequest(
                string.Concat("Ti\ntle\u202E", new string('t', 300)),
                string.Concat("Bo\rdy\t", new string('b', 5_000)),
                [
                    new NotificationAction(
                        string.Concat("dis\nconnect", new string('i', 80)),
                        string.Concat("Dis\tconnect", new string('l', 150))),
                ]),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var call = Assert.Single(session.Calls);
        var applicationName = Assert.IsType<DBusValue.Text>(call.Arguments[0]).Value;
        var title = Assert.IsType<DBusValue.Text>(call.Arguments[3]).Value;
        var body = Assert.IsType<DBusValue.Text>(call.Arguments[4]).Value;
        var actions = Assert.IsType<DBusValue.TextArray>(call.Arguments[5]).Values;

        AssertSafeText(applicationName, 128);
        Assert.StartsWith("Core\\nTest\\u202E", applicationName, StringComparison.Ordinal);
        AssertSafeText(title, 256);
        Assert.StartsWith("Ti\\ntle\\u202E", title, StringComparison.Ordinal);
        AssertSafeText(body, 4_096);
        Assert.StartsWith("Bo\\rdy\\t", body, StringComparison.Ordinal);
        Assert.Equal(4, actions.Count);
        Assert.Equal(NotificationAction.DefaultId, actions[0]);
        AssertSafeText(actions[2], 64);
        Assert.StartsWith("dis\\nconnect", actions[2], StringComparison.Ordinal);
        AssertSafeText(actions[3], 128);
        Assert.StartsWith("Dis\\tconnect", actions[3], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Malformed_availability_replies_fail_as_dbus_failed()
    {
        var session = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(new DBusValue.Text("not a boolean")),
        };
        using var notifier = new SessionBusNotifier("Core Test", () => session);

        var result = await notifier.IsAvailableAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, result.Error.Code);
        Assert.False(session.Disposed);
    }

    [Fact]
    public async Task Closing_a_notification_reports_failures_and_resets_an_unhealthy_session()
    {
        var first = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusTimeout, "timed out")),
        };
        var second = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        var queue = new Queue<FakeDBusSession>([first, second]);
        var created = 0;
        using var notifier = new SessionBusNotifier(
            "Core Test",
            () =>
            {
                created++;
                return queue.Count > 0 ? queue.Dequeue() : null;
            });

        var failed = await notifier.CloseNotificationAsync(42, TestContext.Current.CancellationToken);

        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, failed.Error.Code);
        Assert.True(first.Disposed);

        var closed = await notifier.CloseNotificationAsync(42, TestContext.Current.CancellationToken);
        Assert.True(closed.IsSuccess);
        Assert.Equal(2, created);
        Assert.Single(second.Calls, call => call.Member == "CloseNotification");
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
