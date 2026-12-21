// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;
using Core.Results;

namespace Core.Platform.Linux.Tests;

public sealed class LinuxBackgroundServiceTests
{
    [Fact]
    public async Task The_watcher_probe_checks_the_status_notifier_watcher_name()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Flag(true)),
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        var call = Assert.Single(session.Calls);
        Assert.Equal("org.freedesktop.DBus", call.Destination);
        Assert.Equal("/org/freedesktop/DBus", call.Path);
        Assert.Equal("org.freedesktop.DBus", call.Interface);
        Assert.Equal("NameHasOwner", call.Member);
        Assert.Equal("org.kde.StatusNotifierWatcher", Assert.IsType<DBusValue.Text>(Assert.Single(call.Arguments)).Value);

        session.CallHandler = call2 => Result<DBusValue>.Success(new DBusValue.Flag(false));
        var missing = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);
        Assert.True(missing.IsSuccess);
        Assert.False(missing.Value);
    }

    [Fact]
    public async Task The_watcher_probe_reports_a_missing_session_bus()
    {
        using var service = new LinuxBackgroundService(() => null);

        var result = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, result.Error.Code);
    }

    [Fact]
    public async Task The_watcher_probe_propagates_a_dbus_failure_as_a_result()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "failed")),
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, result.Error.Code);

        session.CallHandler = call => Result<DBusValue>.Success(new DBusValue.Text("not a bool"));
        var malformed = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);
        Assert.True(malformed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, malformed.Error.Code);
    }

    [Fact]
    public async Task A_failing_session_factory_is_reported_as_unavailable()
    {
        using var service = new LinuxBackgroundService(() => throw new ArgumentException("bad address"));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        var tray = await service.IsTrayAvailableAsync(cancellation.Token);
        var status = await service.SetStatusAsync("Ready", cancellation.Token);

        Assert.True(tray.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, tray.Error.Code);
        Assert.True(status.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, status.Error.Code);
    }

    [Fact]
    public async Task A_failed_session_is_disposed_and_replaced_on_retry()
    {
        var first = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusUnavailable, "gone")),
        };
        var second = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Flag(true)),
        };
        var queue = new Queue<FakeDBusSession>([first, second]);
        var created = 0;
        using var service = new LinuxBackgroundService(() =>
        {
            created++;
            return queue.Count > 0 ? queue.Dequeue() : null;
        });

        var failed = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);
        var retried = await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);

        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, failed.Error.Code);
        Assert.True(first.Disposed);
        Assert.True(retried.IsSuccess);
        Assert.True(retried.Value);
        Assert.Equal(2, created);
        service.Dispose();
        Assert.True(second.Disposed);
    }

    [Fact]
    public async Task The_watcher_probe_honors_caller_cancellation()
    {
        var session = new FakeDBusSession
        {
            AsyncCallHandler = async (call, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return Result<DBusValue>.Success(new DBusValue.Flag(true));
            },
        };
        using var service = new LinuxBackgroundService(() => session);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.IsTrayAvailableAsync(cancellation.Token).AsTask());
    }

    [Fact]
    public async Task Request_background_sends_a_handle_token_reason_and_autostart_and_returns_the_response()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call =>
        {
            if (call.Member == "RequestBackground")
            {
                session.Emit(
                    "org.freedesktop.portal.Request",
                    "Response",
                    new DBusValue.Structure(
                    [
                        new DBusValue.Unsigned(0),
                        new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                        {
                            ["background"] = new DBusValue.Flag(true),
                            ["autostart"] = new DBusValue.Flag(true),
                        }),
                    ]));
                return Result<DBusValue>.Success(new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/probe_1"));
            }

            return Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "unexpected call"));
        };
        using var service = new LinuxBackgroundService(() => session);
        var request = new BackgroundRequest(
            "Keep syncing mail in the background",
            Autostart: true,
            ParentWindow: "wayland:app",
            HandleToken: "probe_1");

        var result = await service.RequestBackgroundAsync(request, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Background);
        Assert.True(result.Value.Autostart);
        var call = Assert.Single(session.Calls);
        Assert.Equal("org.freedesktop.portal.Desktop", call.Destination);
        Assert.Equal("/org/freedesktop/portal/desktop", call.Path);
        Assert.Equal("org.freedesktop.portal.Background", call.Interface);
        Assert.Equal("RequestBackground", call.Member);
        Assert.Equal("wayland:app", Assert.IsType<DBusValue.Text>(call.Arguments[0]).Value);
        var options = Assert.IsType<DBusValue.Dictionary>(call.Arguments[1]);
        Assert.Equal("probe_1", Assert.IsType<DBusValue.Text>(options.Entries["handle_token"]).Value);
        Assert.Equal("Keep syncing mail in the background", Assert.IsType<DBusValue.Text>(options.Entries["reason"]).Value);
        Assert.True(Assert.IsType<DBusValue.Flag>(options.Entries["autostart"]).Value);
        Assert.Equal(1, session.DisposedSubscriptions);
        Assert.Equal(0, session.ActiveSubscriptions);
        var rule = Assert.Single(session.Rules);
        Assert.Equal("/org/freedesktop/portal/desktop/request/1_42/probe_1", rule.Path);
        Assert.Equal("org.freedesktop.portal.Request", rule.Interface);
        Assert.Equal("Response", rule.Member);
    }

    [Fact]
    public async Task Request_background_sanitizes_and_bounds_the_parent_window()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call =>
        {
            if (call.Member == "RequestBackground")
            {
                session.Emit(
                    "org.freedesktop.portal.Request",
                    "Response",
                    new DBusValue.Structure(
                    [
                        new DBusValue.Unsigned(0),
                        new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                        {
                            ["background"] = new DBusValue.Flag(true),
                        }),
                    ]));
                return Result<DBusValue>.Success(
                    new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token"));
            }

            return Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "unexpected call"));
        };
        using var service = new LinuxBackgroundService(() => session);
        var parent = string.Concat("way\nland\t", new string('p', 150), "\u202E");

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest("reason", ParentWindow: parent, HandleToken: "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var call = Assert.Single(session.Calls);
        var forwarded = Assert.IsType<DBusValue.Text>(call.Arguments[0]).Value;
        Assert.InRange(forwarded.Length, 1, 128);
        Assert.StartsWith("way land p", forwarded, StringComparison.Ordinal);
        Assert.DoesNotContain(forwarded, character =>
            char.IsControl(character) ||
            character is '\u2028' or '\u2029' ||
            character is >= '\u202A' and <= '\u202E' ||
            character is >= '\u2066' and <= '\u2069');
    }

    [Fact]
    public async Task Request_background_generates_a_valid_token_and_omits_false_autostart()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call =>
        {
            var options = (DBusValue.Dictionary)call.Arguments[1];
            var token = ((DBusValue.Text)options.Entries["handle_token"]).Value;
            session.Emit(
                "org.freedesktop.portal.Request",
                "Response",
                new DBusValue.Structure(
                [
                    new DBusValue.Unsigned(0),
                    new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                    {
                        ["background"] = new DBusValue.Flag(true),
                    }),
                ]));
            return Result<DBusValue>.Success(
                new DBusValue.Path($"/org/freedesktop/portal/desktop/request/1_42/{token}"));
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest("Keep running"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Autostart);
        var options = Assert.IsType<DBusValue.Dictionary>(session.Calls[0].Arguments[1]);
        var token = Assert.IsType<DBusValue.Text>(options.Entries["handle_token"]).Value;
        Assert.StartsWith("core_", token, StringComparison.Ordinal);
        Assert.DoesNotContain("autostart", options.Entries.Keys);
        var rule = Assert.Single(session.Rules);
        Assert.Equal($"/org/freedesktop/portal/desktop/request/1_42/{token}", rule.Path);
        Assert.Equal(0, session.ActiveSubscriptions);
    }

    [Fact]
    public async Task Request_background_maps_portal_denial_and_failure_to_expected_outcomes()
    {
        foreach (var (code, expected) in new[]
        {
            (1u, CoreErrorCodes.BackgroundDenied),
            (2u, CoreErrorCodes.DbusFailed),
        })
        {
            var session = new FakeDBusSession();
            session.CallHandler = call =>
            {
                session.Emit(
                    "org.freedesktop.portal.Request",
                    "Response",
                    new DBusValue.Structure(
                    [
                        new DBusValue.Unsigned(code),
                        new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)),
                    ]));
                return Result<DBusValue>.Success(new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token"));
            };
            using var service = new LinuxBackgroundService(() => session);

            var result = await service.RequestBackgroundAsync(
                new BackgroundRequest("reason", HandleToken: "token"),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsFailure);
            Assert.Equal(expected, result.Error.Code);
        }

        var deniedSession = new FakeDBusSession();
        deniedSession.CallHandler = call =>
        {
            deniedSession.Emit(
                "org.freedesktop.portal.Request",
                "Response",
                new DBusValue.Structure(
                [
                    new DBusValue.Unsigned(0),
                    new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                    {
                        ["background"] = new DBusValue.Flag(false),
                    }),
                ]));
            return Result<DBusValue>.Success(new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token"));
        };
        using var deniedService = new LinuxBackgroundService(() => deniedSession);
        var denied = await deniedService.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            TestContext.Current.CancellationToken);
        Assert.True(denied.IsFailure);
        Assert.Equal(CoreErrorCodes.BackgroundDenied, denied.Error.Code);
    }

    [Fact]
    public async Task Request_background_times_out_resets_the_session_and_retries()
    {
        var first = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(
                new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token")),
        };
        var second = new FakeDBusSession();
        second.CallHandler = call =>
        {
            if (call.Member == "RequestBackground")
            {
                second.Emit(
                    "org.freedesktop.portal.Request",
                    "Response",
                    new DBusValue.Structure(
                    [
                        new DBusValue.Unsigned(0),
                        new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                        {
                            ["background"] = new DBusValue.Flag(true),
                        }),
                    ]));
                return Result<DBusValue>.Success(
                    new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token"));
            }

            return Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusFailed, "unexpected call"));
        };
        var queue = new Queue<FakeDBusSession>([first, second]);
        var created = 0;
        using var service = new LinuxBackgroundService(() =>
        {
            created++;
            return queue.Count > 0 ? queue.Dequeue() : null;
        });

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest(
                "reason",
                HandleToken: "token",
                ResponseTimeout: TimeSpan.FromMilliseconds(40)),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, result.Error.Code);
        Assert.True(first.Disposed);
        Assert.Equal(0, first.ActiveSubscriptions);
        Assert.Equal(1, first.DisposedSubscriptions);
        Assert.Equal(1, created);

        var retried = await service.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            TestContext.Current.CancellationToken);
        Assert.True(retried.IsSuccess);
        Assert.Equal(2, created);
        Assert.Single(second.Calls, call => call.Member == "RequestBackground");
    }

    [Fact]
    public async Task Request_background_propagates_caller_cancellation_and_disposes_the_subscription()
    {
        var session = new FakeDBusSession
        {
            CallHandler = _ => Result<DBusValue>.Success(
                new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token")),
        };
        using var service = new LinuxBackgroundService(() => session);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            cancellation.Token).AsTask());

        Assert.False(session.Disposed);
        Assert.Equal(0, session.ActiveSubscriptions);
        Assert.Equal(1, session.DisposedSubscriptions);
    }

    [Fact]
    public void The_response_timeout_defaults_to_sixty_seconds()
    {
        using var service = new LinuxBackgroundService(() => null);

        Assert.Equal(TimeSpan.FromSeconds(60), service.ResponseTimeout);
    }

    [Fact]
    public async Task A_long_response_timeout_keeps_method_calls_on_the_short_operation_timeout()
    {
        var operationTimeout = TimeSpan.FromMilliseconds(40);
        var session = new FakeDBusSession
        {
            AsyncCallHandler = async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return Result<DBusValue>.Success(new DBusValue.Empty());
            },
        };
        using var service = new LinuxBackgroundService(() => session, operationTimeout);
        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest(
                "reason",
                HandleToken: "token",
                ResponseTimeout: TimeSpan.FromSeconds(30)),
            TestContext.Current.CancellationToken);

        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, result.Error.Code);
        Assert.True(elapsed < TimeSpan.FromSeconds(2));
        Assert.All(session.UniqueNameTimeouts, value => Assert.Equal(operationTimeout, value));
        Assert.All(session.SubscribeTimeouts, value => Assert.Equal(operationTimeout, value));
        Assert.All(session.CallTimeouts, value => Assert.Equal(operationTimeout, value));
        Assert.Equal(1, session.DisposedSubscriptions);
    }

    [Fact]
    public async Task Request_background_rejects_a_non_positive_response_timeout()
    {
        var session = new FakeDBusSession();
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest("reason", ResponseTimeout: TimeSpan.Zero),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.BackgroundInvalidRequest, result.Error.Code);
        Assert.Empty(session.Calls);
    }

    [Fact]
    public async Task Request_background_propagates_unique_name_and_call_failures_and_cleans_up()
    {
        var noName = new FakeDBusSession { UniqueName = null };
        using var noNameService = new LinuxBackgroundService(() => noName);
        var unnamed = await noNameService.RequestBackgroundAsync(
            new BackgroundRequest("reason"),
            TestContext.Current.CancellationToken);
        Assert.True(unnamed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, unnamed.Error.Code);

        var nameError = new FakeDBusSession
        {
            UniqueNameError = new CoreError(CoreErrorCodes.DbusFailed, "name failed"),
        };
        using var nameErrorService = new LinuxBackgroundService(() => nameError);
        var failedName = await nameErrorService.RequestBackgroundAsync(
            new BackgroundRequest("reason"),
            TestContext.Current.CancellationToken);
        Assert.True(failedName.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, failedName.Error.Code);

        var callError = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusTimeout, "timed out")),
        };
        using var callErrorService = new LinuxBackgroundService(() => callError);
        var failedCall = await callErrorService.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            TestContext.Current.CancellationToken);
        Assert.True(failedCall.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, failedCall.Error.Code);
        Assert.Equal(0, callError.ActiveSubscriptions);
        Assert.Equal(1, callError.DisposedSubscriptions);
    }

    [Fact]
    public async Task Request_background_reports_a_non_path_or_mismatched_reply_as_a_failure()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, result.Error.Code);
        Assert.Equal(0, session.ActiveSubscriptions);

        var mismatched = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(
                new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/other")),
        };
        using var mismatchedService = new LinuxBackgroundService(
            () => mismatched,
            TimeSpan.FromSeconds(5));
        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        var wrong = await mismatchedService.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "token"),
            TestContext.Current.CancellationToken);

        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        Assert.True(wrong.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusFailed, wrong.Error.Code);
        Assert.True(elapsed < TimeSpan.FromSeconds(2));
        Assert.Equal(0, mismatched.ActiveSubscriptions);
    }

    [Fact]
    public async Task Request_background_handles_malformed_portal_responses_as_failures()
    {
        var bodies = new (DBusValue Body, string Expected)[]
        {
            (new DBusValue.Text("not a response"), CoreErrorCodes.DbusFailed),
            (new DBusValue.Structure([new DBusValue.Unsigned(0)]), CoreErrorCodes.DbusFailed),
            (
                new DBusValue.Structure(
                [
                    new DBusValue.Unsigned(0),
                    new DBusValue.Text("not a dictionary"),
                ]),
                CoreErrorCodes.DbusFailed),
            (
                new DBusValue.Structure(
                [
                    new DBusValue.Unsigned(3),
                    new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)),
                ]),
                CoreErrorCodes.DbusFailed),
            (
                new DBusValue.Structure(
                [
                    new DBusValue.Unsigned(0),
                    new DBusValue.Dictionary(new Dictionary<string, DBusValue>(StringComparer.Ordinal)
                    {
                        ["background"] = new DBusValue.Text("yes"),
                    }),
                ]),
                CoreErrorCodes.BackgroundDenied),
        };

        foreach (var (body, expected) in bodies)
        {
            var session = new FakeDBusSession();
            session.CallHandler = call =>
            {
                session.Emit("org.freedesktop.portal.Request", "Response", body);
                return Result<DBusValue>.Success(
                    new DBusValue.Path("/org/freedesktop/portal/desktop/request/1_42/token"));
            };
            using var service = new LinuxBackgroundService(() => session);

            var result = await service.RequestBackgroundAsync(
                new BackgroundRequest("reason", HandleToken: "token"),
                TestContext.Current.CancellationToken);

            Assert.True(result.IsFailure);
            Assert.Equal(expected, result.Error.Code);
            Assert.Equal(0, session.ActiveSubscriptions);
        }
    }

    [Fact]
    public async Task Disposing_the_service_disposes_the_session()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Flag(false)),
        };
        var service = new LinuxBackgroundService(() => session);

        await service.IsTrayAvailableAsync(TestContext.Current.CancellationToken);
        service.Dispose();

        Assert.True(session.Disposed);
    }

    [Fact]
    public async Task Request_background_rejects_an_invalid_token_and_reports_a_missing_bus()
    {
        var session = new FakeDBusSession();
        using var service = new LinuxBackgroundService(() => session);
        var invalid = await service.RequestBackgroundAsync(
            new BackgroundRequest("reason", HandleToken: "../../bad"),
            TestContext.Current.CancellationToken);
        Assert.True(invalid.IsFailure);
        Assert.Equal(CoreErrorCodes.BackgroundInvalidRequest, invalid.Error.Code);
        Assert.Empty(session.Calls);

        using var unavailable = new LinuxBackgroundService(() => null);
        var missing = await unavailable.RequestBackgroundAsync(
            new BackgroundRequest("reason"),
            TestContext.Current.CancellationToken);
        Assert.True(missing.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, missing.Error.Code);
    }

    [Fact]
    public async Task Set_status_sanitizes_to_one_line_and_at_most_96_characters()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call =>
        {
            if (call.Member == "Get")
            {
                return Result<DBusValue>.Success(new DBusValue.Unsigned(2));
            }

            return Result<DBusValue>.Success(new DBusValue.Empty());
        };
        using var service = new LinuxBackgroundService(() => session);
        var message = string.Concat("  Line one\nLine two\t", new string('x', 120), "  ");

        var result = await service.SetStatusAsync(message, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var setStatus = Assert.Single(session.Calls, call => call.Member == "SetStatus");
        var options = Assert.IsType<DBusValue.Dictionary>(Assert.Single(setStatus.Arguments));
        var text = Assert.IsType<DBusValue.Text>(options.Entries["message"]).Value;
        Assert.True(text.Length <= 96);
        Assert.DoesNotContain('\n', text);
        Assert.DoesNotContain('\r', text);
        Assert.DoesNotContain('\t', text);
        Assert.StartsWith("Line one Line two", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Set_status_reports_portal_version_one_and_unknown_method_gracefully()
    {
        var v1 = new FakeDBusSession
        {
            CallHandler = call => call.Member == "Get"
                ? Result<DBusValue>.Success(new DBusValue.Unsigned(1))
                : Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var v1Service = new LinuxBackgroundService(() => v1);
        var v1Result = await v1Service.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
        Assert.True(v1Result.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnsupported, v1Result.Error.Code);
        Assert.DoesNotContain(v1.Calls, call => call.Member == "SetStatus");

        var unknown = new FakeDBusSession();
        unknown.CallHandler = call => call.Member == "Get"
            ? Result<DBusValue>.Success(new DBusValue.Unsigned(2))
            : Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusUnsupported, "unknown method"));
        using var unknownService = new LinuxBackgroundService(() => unknown);
        var unknownResult = await unknownService.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
        Assert.True(unknownResult.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnsupported, unknownResult.Error.Code);

        var malformed = new FakeDBusSession
        {
            CallHandler = call => call.Member == "Get"
                ? Result<DBusValue>.Success(new DBusValue.Text("two"))
                : Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var malformedService = new LinuxBackgroundService(() => malformed);
        var malformedResult = await malformedService.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
        Assert.True(malformedResult.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnsupported, malformedResult.Error.Code);
        Assert.DoesNotContain(malformed.Calls, call => call.Member == "SetStatus");
    }

    [Fact]
    public async Task Set_status_maps_a_timeout_and_missing_bus_to_expected_failures()
    {
        var timeout = new FakeDBusSession
        {
            CallHandler = call => call.Member == "Get"
                ? Result<DBusValue>.Success(new DBusValue.Unsigned(2))
                : Result<DBusValue>.Failure(new CoreError(CoreErrorCodes.DbusTimeout, "timed out")),
        };
        using var timeoutService = new LinuxBackgroundService(() => timeout);
        var timedOut = await timeoutService.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
        Assert.True(timedOut.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusTimeout, timedOut.Error.Code);

        using var unavailable = new LinuxBackgroundService(() => null);
        var missing = await unavailable.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
        Assert.True(missing.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, missing.Error.Code);
    }

    [Fact]
    public async Task Capabilities_report_portal_version_tray_and_notifications()
    {
        var session = new FakeDBusSession();
        session.CallHandler = call =>
        {
            if (call.Member == "NameHasOwner")
            {
                var name = ((DBusValue.Text)call.Arguments[0]).Value;
                return Result<DBusValue>.Success(new DBusValue.Flag(
                    name == "org.kde.StatusNotifierWatcher"));
            }

            return Result<DBusValue>.Success(new DBusValue.Unsigned(2));
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var capabilities = result.Value;
        Assert.True(capabilities.PortalAvailable);
        Assert.Equal(2u, capabilities.PortalVersion);
        Assert.True(capabilities.BackgroundSupported);
        Assert.True(capabilities.AutostartSupported);
        Assert.True(capabilities.StatusSupported);
        Assert.True(capabilities.TrayAvailable);
        Assert.False(capabilities.NotificationsAvailable);
        Assert.Equal(3, session.Calls.Count);
        Assert.Equal(2, session.Calls.Count(call => call.Member == "NameHasOwner"));
        var versionCall = Assert.Single(session.Calls, call => call.Member == "Get");
        Assert.Equal("org.freedesktop.DBus.Properties", versionCall.Interface);
        Assert.DoesNotContain(
            session.Calls,
            call => call.Member is "RequestBackground" or "SetStatus" or "CloseNotification" or "Notify");

        var v1 = new FakeDBusSession
        {
            CallHandler = call => call.Member == "NameHasOwner"
                ? Result<DBusValue>.Success(new DBusValue.Flag(false))
                : Result<DBusValue>.Success(new DBusValue.Unsigned(1)),
        };
        using var v1Service = new LinuxBackgroundService(() => v1);
        var v1Result = await v1Service.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
        Assert.True(v1Result.IsSuccess);
        Assert.True(v1Result.Value.PortalAvailable);
        Assert.Equal(1u, v1Result.Value.PortalVersion);
        Assert.True(v1Result.Value.BackgroundSupported);
        Assert.True(v1Result.Value.AutostartSupported);
        Assert.False(v1Result.Value.StatusSupported);
        Assert.Equal(3, v1.Calls.Count);
        Assert.DoesNotContain(
            v1.Calls,
            call => call.Member is "RequestBackground" or "SetStatus" or "CloseNotification" or "Notify");

        using var unavailable = new LinuxBackgroundService(() => null);
        var missing = await unavailable.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
        Assert.True(missing.IsSuccess);
        Assert.False(missing.Value.PortalAvailable);
        Assert.Equal(0u, missing.Value.PortalVersion);
        Assert.False(missing.Value.TrayAvailable);
        Assert.False(missing.Value.NotificationsAvailable);
    }

    [Fact]
    public async Task Clear_status_sends_an_empty_message_and_requires_version_two()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => call.Member == "Get"
                ? Result<DBusValue>.Success(new DBusValue.Unsigned(2))
                : Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.ClearStatusAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var setStatus = Assert.Single(session.Calls, call => call.Member == "SetStatus");
        var options = Assert.IsType<DBusValue.Dictionary>(Assert.Single(setStatus.Arguments));
        Assert.Equal(string.Empty, Assert.IsType<DBusValue.Text>(options.Entries["message"]).Value);

        var v1 = new FakeDBusSession
        {
            CallHandler = call => call.Member == "Get"
                ? Result<DBusValue>.Success(new DBusValue.Unsigned(1))
                : Result<DBusValue>.Success(new DBusValue.Empty()),
        };
        using var v1Service = new LinuxBackgroundService(() => v1);
        var unsupported = await v1Service.ClearStatusAsync(TestContext.Current.CancellationToken);
        Assert.True(unsupported.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnsupported, unsupported.Error.Code);
        Assert.DoesNotContain(v1.Calls, call => call.Member == "SetStatus");

        using var unavailable = new LinuxBackgroundService(() => null);
        var missing = await unavailable.ClearStatusAsync(TestContext.Current.CancellationToken);
        Assert.True(missing.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, missing.Error.Code);
    }

    [Fact]
    public async Task Set_status_rejects_a_control_only_message_as_invalid()
    {
        var session = new FakeDBusSession
        {
            CallHandler = call => Result<DBusValue>.Success(new DBusValue.Unsigned(2)),
        };
        using var service = new LinuxBackgroundService(() => session);

        var result = await service.SetStatusAsync("\u0001", TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(CoreErrorCodes.BackgroundInvalidRequest, result.Error.Code);
        Assert.Empty(session.Calls);
    }
}
