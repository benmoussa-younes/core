// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Core.UI.Hosting;
using Core.Diagnostics;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.Notifications;
using Core.Platform.Linux;
using Core.Platform;
using Core.Primitives;
using Core.Results;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class CoreHostTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), string.Concat("bc-", Guid.NewGuid().ToString("N")));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task It_creates_the_paths_diagnostics_and_single_start()
    {
        var host = CreateHost().Value;

        Assert.True(Directory.Exists(host.Paths.StateDirectory));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
            File.GetUnixFileMode(host.Paths.StateDirectory));
        Assert.True(host.TryStart());
        Assert.True(host.TryStart());

        host.Logger.Log(LogLevel.Information, "host probe");
        Assert.Contains("host probe", File.ReadAllText(host.Paths.StateFile("application.log")), StringComparison.Ordinal);

        Assert.NotNull(host.Journal);
        Assert.NotNull(host.CrashLog);
        Assert.NotNull(host.Processes);
        Assert.NotNull(host.Links);
        Assert.NotNull(host.Notifier);
        Assert.Null(host.SingleInstance);
        Assert.False(host.Stopping.IsCancellationRequested);

        await host.DisposeAsync();
        await host.DisposeAsync();
        Assert.Throws<ObjectDisposedException>(() => host.TryStart());
    }

    [Fact]
    public async Task Two_launches_of_the_same_application_share_one_instance()
    {
        var application = string.Concat("lock-", Guid.NewGuid().ToString("N")[..8]);
        var firstResult = CreateHost(application, singleInstance: true);
        Assert.True(firstResult.IsSuccess, firstResult.IsSuccess ? string.Empty : firstResult.Error.Message);
        var first = firstResult.Value;
        var secondResult = CreateHost(application, singleInstance: true);
        Assert.True(secondResult.IsSuccess, secondResult.IsSuccess ? string.Empty : secondResult.Error.Message);
        var second = secondResult.Value;

        Assert.True(first.TryStart());
        Assert.False(second.TryStart());
        Assert.NotNull(first.SingleInstance);

        await second.ShutdownAsync();
        await first.ShutdownAsync();
    }

    [Fact]
    public async Task A_second_launch_forwards_the_activation_and_payload()
    {
        var application = string.Concat("forward-", Guid.NewGuid().ToString("N")[..8]);
        var host = CreateHost(application, singleInstance: true).Value;
        Assert.True(host.TryStart());

        var requested = new TaskCompletionSource();
        var received = new TaskCompletionSource<byte[]>();
        host.ActivationRequested += () => requested.TrySetResult();
        host.Activated += bytes => received.TrySetResult(bytes);

        var payload = Encoding.UTF8.GetBytes("document.md");
        using var sender = new SingleInstanceLock(((SingleInstanceLock)host.SingleInstance!).SocketPath);
        Assert.False(sender.TryAcquire(payload));

        await received.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        Assert.False(requested.Task.IsCompleted);

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task A_payload_without_a_subscriber_is_ignored()
    {
        var host = CreateHost().Value;

        host.OnActivated(Encoding.UTF8.GetBytes("document.md"));
        host.OnActivated(ReadOnlyMemory<byte>.Empty);

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task A_payloadless_second_launch_requests_surface()
    {
        var application = string.Concat("surface-", Guid.NewGuid().ToString("N")[..8]);
        var host = CreateHost(application, singleInstance: true).Value;
        Assert.True(host.TryStart());

        var requested = new TaskCompletionSource();
        var received = new TaskCompletionSource<byte[]>();
        host.ActivationRequested += () => requested.TrySetResult();
        host.Activated += bytes => received.TrySetResult(bytes);

        using var sender = new SingleInstanceLock(((SingleInstanceLock)host.SingleInstance!).SocketPath);
        Assert.False(sender.TryAcquire());

        await requested.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        Assert.False(received.Task.IsCompleted);

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task Attaching_the_crash_handler_writes_the_crash_log()
    {
        var host = CreateHost().Value;
        var crashPath = host.CrashLog.Path;

        await Headless.Dispatch(() =>
        {
            var application = Assert.IsAssignableFrom<CoreApplication>(Application.Current);
            var previous = application.UnhandledExceptionHandler;

            host.Attach(application);
            application.ReportUnhandledException(new InvalidOperationException("host probe"));

            application.UnhandledExceptionHandler = previous;
            host.ShutdownAsync().AsTask().GetAwaiter().GetResult();
            Assert.Throws<ObjectDisposedException>(() => host.Attach(application));
        });

        Assert.Contains("host probe", File.ReadAllText(crashPath), StringComparison.Ordinal);

        Assert.Contains(
            "host probe",
            File.ReadAllText(host.Paths.StateFile("application.log")),
            StringComparison.Ordinal);

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task A_lock_start_failure_returns_false_and_is_logged()
    {
        var blocked = Path.Combine(_root, "r");
        Directory.CreateDirectory(_root);
        File.WriteAllText(blocked, "not a directory");

        var result = CoreHost.Create(new CoreHostOptions(
            "core",
            "lockfail",
            SingleInstance: true,
            Platform: Platform(new XdgEnvironment(
                _root,
                Path.Combine(_root, "config"),
                Path.Combine(_root, "state"),
                Path.Combine(_root, "data"),
                Path.Combine(_root, "cache"),
                blocked,
                null,
                null))));

        Assert.True(result.IsSuccess, result.IsSuccess ? string.Empty : result.Error.Message);
        var host = result.Value;

        Assert.False(host.TryStart());
        Assert.Contains(
            "single-instance lock could not start",
            File.ReadAllText(host.Paths.StateFile("application.log")),
            StringComparison.Ordinal);
        await host.ShutdownAsync();
    }

    [Fact]
    public async Task A_preexisting_state_directory_keeps_its_mode()
    {
        var state = Path.Combine(_root, "state", "core", "host-test");
        Directory.CreateDirectory(state);
        File.SetUnixFileMode(
            state,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute);

        var host = CreateHost().Value;

        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute,
            File.GetUnixFileMode(state));

        await host.ShutdownAsync();
    }

    [Fact]
    public void Invalid_options_are_typed_failures()
    {
        Assert.Equal(
            "host.platform_required",
            CoreHost.Create(new CoreHostOptions(
                "vendor",
                "app",
                Platform: new CorePlatform(new XdgPathResolver(Environment())))).Error.Code);

        Assert.Equal(
            "host.invalid_options",
            CoreHost.Create(new CoreHostOptions("vendor", "app", LogMaxBytes: 0, Platform: Platform())).Error.Code);

        Assert.Equal(
            "paths.invalid_component",
            CoreHost.Create(new CoreHostOptions("bad/vendor", "app", Platform: Platform())).Error.Code);

        Assert.Equal(
            "xdg.home_unset",
            CoreHost.Create(new CoreHostOptions(
                "vendor",
                "app",
                Platform: Platform(new XdgEnvironment(null, null, null, null, null, null, null, null)))).Error.Code);

        Assert.Equal(
            "host.socket_path_invalid",
            CoreHost.Create(new CoreHostOptions(
                "vendor",
                new string('a', 200),
                Platform: Platform())).Error.Code);

        Assert.Equal(
            "host.runtime_dir_unset",
            CoreHost.Create(new CoreHostOptions(
                "vendor",
                "app",
                SingleInstance: true,
                Platform: Platform(new XdgEnvironment(
                    _root,
                    Path.Combine(_root, "config"),
                    Path.Combine(_root, "state"),
                    Path.Combine(_root, "data"),
                    Path.Combine(_root, "cache"),
                    null,
                    null,
                    null)))).Error.Code);
    }

    [Fact]
    public void An_unwritable_state_directory_is_a_typed_failure()
    {
        var blocked = Path.Combine(_root, "blocked");
        Directory.CreateDirectory(_root);
        File.WriteAllText(blocked, "not a directory");

        var environment = new XdgEnvironment(
            _root,
            Path.Combine(_root, "config"),
            blocked,
            Path.Combine(_root, "data"),
            Path.Combine(_root, "cache"),
            null,
            null,
            null);

        var result = CoreHost.Create(new CoreHostOptions(
            "vendor",
            "app",
            SingleInstance: false,
            Platform: Platform(environment)));

        Assert.Equal("host.state_unwritable", result.Error.Code);
    }

    [Fact]
    public void A_group_or_world_writable_state_directory_is_refused()
    {
        var state = Path.Combine(_root, "state", "vendor", "app");
        Directory.CreateDirectory(state);
        File.SetUnixFileMode(
            state,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute);

        var result = CoreHost.Create(new CoreHostOptions(
            "vendor",
            "app",
            SingleInstance: false,
            Platform: Platform()));

        Assert.Equal("host.state_unwritable", result.Error.Code);
    }

    [Fact]
    public async Task It_creates_one_window_and_shuts_it_down()
    {
        await Headless.Dispatch(() =>
        {
            var host = CreateHost().Value;
            var window = host.CreateWindow();

            Assert.Same(window, host.Window);
            Assert.Throws<InvalidOperationException>(() => host.CreateWindow());

            host.ShutdownAsync().AsTask().GetAwaiter().GetResult();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Two_vendors_sharing_an_application_name_get_distinct_socket_paths(
        bool includeUser)
    {
        var first = CoreHost.Create(new CoreHostOptions(
            "acme",
            "tool",
            SingleInstance: true,
            Platform: Platform(),
            IncludeUserInSingleInstanceName: includeUser)).Value;
        var second = CoreHost.Create(new CoreHostOptions(
            "globex",
            "tool",
            SingleInstance: true,
            Platform: Platform(),
            IncludeUserInSingleInstanceName: includeUser)).Value;

        var firstPath = ((SingleInstanceLock)first.SingleInstance!).SocketPath;
        var secondPath = ((SingleInstanceLock)second.SingleInstance!).SocketPath;

        Assert.NotEqual(firstPath, secondPath);

        await first.ShutdownAsync();
        await second.ShutdownAsync();
    }

    [Fact]
    public async Task A_host_without_the_user_names_the_socket_after_the_product_only()
    {
        var host = CoreHost.Create(new CoreHostOptions(
            "benmoussa",
            "vpn-manager",
            SingleInstance: true,
            Platform: Platform(),
            IncludeUserInSingleInstanceName: false)).Value;

        var socketPath = ((SingleInstanceLock)host.SingleInstance!).SocketPath;

        Assert.Equal(Path.Combine(_root, "run", "benmoussa-vpn-manager.socket"), socketPath);

        Assert.True(host.TryStart());
        Assert.Equal(socketPath, ((SingleInstanceLock)host.SingleInstance!).SocketPath);
        Assert.True(File.Exists(string.Concat(socketPath, ".lock")));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(socketPath));
        Assert.Equal(
            UnixFileMode.UserRead | UnixFileMode.UserWrite,
            File.GetUnixFileMode(string.Concat(socketPath, ".lock")));

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task The_default_host_name_still_carries_the_user()
    {
        var host = CoreHost.Create(new CoreHostOptions(
            "benmoussa",
            "vpn-manager",
            SingleInstance: true,
            Platform: Platform())).Value;

        var user = PathComponent.Validate(System.Environment.UserName).ValueOr("user");

        Assert.Equal(
            Path.Combine(_root, "run", $"benmoussa-vpn-manager-{user}.sock"),
            ((SingleInstanceLock)host.SingleInstance!).SocketPath);

        await host.ShutdownAsync();
    }

    [Fact]
    public async Task Two_launches_without_the_user_share_one_instance()
    {
        var options = new CoreHostOptions(
            "benmoussa",
            "vpn-manager",
            SingleInstance: true,
            Platform: Platform(),
            IncludeUserInSingleInstanceName: false);
        var first = CoreHost.Create(options).Value;
        var second = CoreHost.Create(options).Value;

        Assert.True(first.TryStart());
        Assert.False(second.TryStart());

        await second.ShutdownAsync();
        await first.ShutdownAsync();
    }

    [Fact]
    public void A_socket_path_over_the_kernel_limit_is_refused_without_the_user()
    {
        Assert.Equal(
            "host.socket_path_invalid",
            CoreHost.Create(new CoreHostOptions(
                "vendor",
                new string('a', 200),
                SingleInstance: true,
                Platform: Platform(),
                IncludeUserInSingleInstanceName: false)).Error.Code);
    }

    [Fact]
    public void A_host_without_a_runtime_directory_fails_without_the_user()
    {
        var result = CoreHost.Create(new CoreHostOptions(
            "benmoussa",
            "vpn-manager",
            SingleInstance: true,
            Platform: Platform(new XdgEnvironment(
                _root,
                Path.Combine(_root, "config"),
                Path.Combine(_root, "state"),
                Path.Combine(_root, "data"),
                Path.Combine(_root, "cache"),
                null,
                null,
                null)),
            IncludeUserInSingleInstanceName: false));

        Assert.Equal("host.runtime_dir_unset", result.Error.Code);
    }

    [Fact]
    public async Task A_host_that_has_shut_down_ignores_a_late_activation()
    {
        var host = CreateHost(singleInstance: true).Value;
        await host.ShutdownAsync();

        var raised = false;
        host.Activated += _ => raised = true;

        host.OnActivated(new byte[] { 1 });

        Assert.False(raised);
    }

    [Fact]
    public async Task Background_close_hides_the_window_keeps_the_host_alive_and_raises_the_event()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            host.Background.CloseBehavior = CloseBehavior.Background;
            var window = host.CreateWindow();
            var requested = false;
            host.Background.BackgroundRequested += () => requested = true;
            window.Show();

            window.RequestClose();

            Assert.False(window.IsVisible);
            Assert.True(requested);
            Assert.False(host.Stopping.IsCancellationRequested);

            await host.ShutdownAsync();
            Assert.True(background.Disposed);
        });
    }

    [Fact]
    public async Task Activation_shows_a_hidden_window_and_raises_the_existing_events()
    {
        await Headless.Dispatch(async () =>
        {
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(new FakeBackgroundService())))
                .Value;
            var window = host.CreateWindow();
            window.CloseBehavior = CloseBehavior.Background;
            window.Show();
            window.HideWindow();
            var requested = false;
            var activated = false;
            var visibleWhenRequested = false;
            host.ActivationRequested += () =>
            {
                requested = true;
                visibleWhenRequested = window.IsVisible;
            };
            host.Activated += _ => activated = true;

            host.OnActivated(ReadOnlyMemory<byte>.Empty);

            Assert.True(window.IsVisible);
            Assert.True(requested);
            Assert.True(visibleWhenRequested);

            window.HideWindow();
            host.OnActivated(Encoding.UTF8.GetBytes("document.md"));

            Assert.True(window.IsVisible);
            Assert.True(activated);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Tray_availability_follows_the_background_probe_and_no_ops_when_unavailable()
    {
        await Headless.Dispatch(async () =>
        {
            var unavailable = new FakeBackgroundService { TrayAvailable = false };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(unavailable))).Value;
            host.CreateWindow();

            Assert.False(host.Background.IsTrayAvailable);
            host.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));
            var icons = TrayIcon.GetIcons(Application.Current!);
            Assert.True(icons is null || icons.Count == 0);
            host.Background.HideTray();
            await host.ShutdownAsync();

            var available = new FakeBackgroundService { TrayAvailable = true };
            var second = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(available))).Value;
            second.CreateWindow();

            Assert.True(second.Background.IsTrayAvailable);
            second.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));
            Assert.Single(TrayIcon.GetIcons(Application.Current!)!);
            second.Background.HideTray();
            await second.ShutdownAsync();
            Assert.Empty(TrayIcon.GetIcons(Application.Current!)!);
        });
    }

    [Fact]
    public async Task A_late_tray_probe_after_shutdown_does_not_refresh_a_disposed_tray()
    {
        await Headless.Dispatch(async () =>
        {
            var probe = new TaskCompletionSource<Result<bool>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var probeToken = CancellationToken.None;
            var background = new FakeBackgroundService
            {
                TrayProbe = token =>
                {
                    probeToken = token;
                    return new ValueTask<Result<bool>>(probe.Task);
                },
            };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            var availability = new List<bool>();
            host.CreateWindow();
            host.Background.TrayAvailabilityChanged += availability.Add;
            host.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));

            await host.ShutdownAsync();

            Assert.True(probeToken.IsCancellationRequested);
            Assert.Equal(1, background.DisposeCount);
            probe.SetResult(Result<bool>.Success(true));
            await Task.Delay(50, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            Assert.False(host.Background.IsTrayAvailable);
            Assert.Empty(availability);
            var icons = TrayIcon.GetIcons(Application.Current!);
            Assert.True(icons is null || icons.Count == 0);
        });
    }

    [Fact]
    public async Task An_asynchronous_tray_probe_refreshes_a_pending_show()
    {
        await Headless.Dispatch(async () =>
        {
            var probe = new TaskCompletionSource<Result<bool>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var background = new FakeBackgroundService
            {
                TrayProbe = _ => new ValueTask<Result<bool>>(probe.Task),
            };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            host.CreateWindow();

            Assert.False(host.Background.IsTrayAvailable);
            host.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));
            var before = TrayIcon.GetIcons(Application.Current!);
            Assert.True(before is null || before.Count == 0);

            probe.SetResult(Result<bool>.Success(true));
            await WaitForAsync(() => host.Background.IsTrayAvailable);
            for (var attempt = 0; attempt < 20; attempt++)
            {
                Dispatcher.UIThread.RunJobs();
                if (TrayIcon.GetIcons(Application.Current!) is { Count: > 0 })
                {
                    break;
                }

                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            Assert.True(host.Background.IsTrayAvailable);
            Assert.Single(TrayIcon.GetIcons(Application.Current!)!);
            await host.ShutdownAsync();
            Assert.Equal(1, background.DisposeCount);
            await host.ShutdownAsync();
            Assert.Equal(1, background.DisposeCount);
        });
    }

    [Fact]
    public async Task A_tray_or_status_probe_failure_degrades_to_results()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService
            {
                TrayError = new CoreError(CoreErrorCodes.DbusUnavailable, "no bus"),
                StatusError = new CoreError(CoreErrorCodes.DbusUnavailable, "no bus"),
                RequestError = new CoreError(CoreErrorCodes.BackgroundDenied, "denied"),
            };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            host.CreateWindow();

            Assert.False(host.Background.IsTrayAvailable);
            host.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));
            var icons = TrayIcon.GetIcons(Application.Current!);
            Assert.True(icons is null || icons.Count == 0);

            var status = await host.Background.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
            Assert.True(status.IsFailure);
            Assert.Equal(CoreErrorCodes.DbusUnavailable, status.Error.Code);
            var request = await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason"),
                TestContext.Current.CancellationToken);
            Assert.True(request.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundDenied, request.Error.Code);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task The_host_exposes_the_background_status_update_and_degrades_without_the_port()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            Assert.True((await host.Background.SetStatusAsync("Ready", TestContext.Current.CancellationToken)).IsSuccess);
            Assert.Equal(["Ready"], background.StatusMessages);
            await host.ShutdownAsync();

            var plain = CreateHost(platform: FakePlatform(new FakeHostServices(new FakeActionableNotifier()))).Value;
            Assert.False(plain.Background.IsTrayAvailable);
            var status = await plain.Background.SetStatusAsync("Ready", TestContext.Current.CancellationToken);
            Assert.True(status.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, status.Error.Code);
            var clear = await plain.Background.ClearStatusAsync(TestContext.Current.CancellationToken);
            Assert.True(clear.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, clear.Error.Code);
            var request = await plain.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason"),
                TestContext.Current.CancellationToken);
            Assert.True(request.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, request.Error.Code);
            var capabilities = await plain.Background.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
            Assert.True(capabilities.IsSuccess);
            Assert.False(capabilities.Value.PortalAvailable);
            Assert.False(capabilities.Value.StatusSupported);
            Assert.False(capabilities.Value.TrayAvailable);
            var refresh = await plain.Background.RefreshTrayAvailabilityAsync(TestContext.Current.CancellationToken);
            Assert.True(refresh.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, refresh.Error.Code);
            plain.CreateWindow();
            plain.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));
            var icons = TrayIcon.GetIcons(Application.Current!);
            Assert.True(icons is null || icons.Count == 0);
            await plain.ShutdownAsync();
            var afterShutdown = await plain.Background.ClearStatusAsync(TestContext.Current.CancellationToken);
            Assert.True(afterShutdown.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, afterShutdown.Error.Code);
        });
    }

    [Fact]
    public async Task The_background_notifications_degrade_without_an_actionable_notifier()
    {
        await Headless.Dispatch(async () =>
        {
            var plainNotifier = new FakePlainNotifier();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(
                new FakeBackgroundService(),
                plainNotifier))).Value;
            Assert.IsNotAssignableFrom<IActionableNotifier>(host.Notifier);

            var sent = await host.Background.NotifyAsync(
                new NotificationRequest("Title", "Body"),
                TestContext.Current.CancellationToken);
            var closed = await host.Background.CloseNotificationAsync(
                1,
                TestContext.Current.CancellationToken);

            Assert.True(sent.IsFailure);
            Assert.Equal(CoreErrorCodes.NotificationUnavailable, sent.Error.Code);
            Assert.True(closed.IsFailure);
            Assert.Equal(CoreErrorCodes.NotificationUnavailable, closed.Error.Code);

            await host.ShutdownAsync();

            var afterSend = await host.Background.NotifyAsync(
                new NotificationRequest("Title", "Body"),
                TestContext.Current.CancellationToken);
            var afterClose = await host.Background.CloseNotificationAsync(
                1,
                TestContext.Current.CancellationToken);
            Assert.True(afterSend.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, afterSend.Error.Code);
            Assert.True(afterClose.IsFailure);
            Assert.Equal(CoreErrorCodes.BackgroundUnavailable, afterClose.Error.Code);
        });
    }

    [Fact]
    public async Task The_background_api_defaults_to_quit_and_accepts_background_opt_in()
    {
        await Headless.Dispatch(async () =>
        {
            var platform = new XdgPathResolver(Environment());
            var host = CoreHost.Create(new CoreHostOptions(
                "core",
                "default-close",
                SingleInstance: false,
                Platform: new CorePlatform(
                    platform,
                    new FakeBackgroundHostServices(new FakeBackgroundService())))).Value;
            var window = host.CreateWindow();

            Assert.Equal(CloseBehavior.Quit, host.Background.CloseBehavior);
            Assert.Equal(CloseBehavior.Quit, window.CloseBehavior);

            host.Background.CloseBehavior = CloseBehavior.Background;

            Assert.Equal(CloseBehavior.Background, host.Background.CloseBehavior);
            Assert.Equal(CloseBehavior.Background, window.CloseBehavior);
            Assert.Throws<ArgumentOutOfRangeException>(() => host.Background.CloseBehavior = (CloseBehavior)99);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Notification_default_action_shows_the_window_and_product_actions_are_forwarded()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService();
            var notifier = new FakeActionableNotifier();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background, notifier))).Value;
            var window = host.CreateWindow();
            window.Show();
            window.HideWindow();
            var events = new List<NotificationActionEvent>();
            host.Background.NotificationActionInvoked += events.Add;

            notifier.Raise(new NotificationActionEvent(5, NotificationAction.DefaultId));

            Assert.True(window.IsVisible);

            notifier.Raise(new NotificationActionEvent(5, "disconnect"));

            Assert.Equal([new NotificationActionEvent(5, "disconnect")], events);

            await host.ShutdownAsync();
            Assert.True(notifier.Disposed);
            Assert.Equal(1, notifier.DisposeCount);
        });
    }

    [Fact]
    public async Task The_background_api_queues_tray_and_shows_the_window_directly()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            Assert.True(host.Background.IsTrayAvailable);
            host.Background.CloseBehavior = CloseBehavior.Background;
            host.Background.ShowTray("Core", new CommandSet([new AppCommand("quit", "Quit")]));

            var window = host.CreateWindow();
            Assert.Equal(CloseBehavior.Background, window.CloseBehavior);
            Assert.Single(TrayIcon.GetIcons(Application.Current!)!);

            window.Show();
            window.HideWindow();
            host.Background.ShowWindow();
            Assert.True(window.IsVisible);

            host.Background.HideTray();
            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Background_close_can_be_denied_and_approved_before_hide()
    {
        await Headless.Dispatch(async () =>
        {
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(new FakeBackgroundService())))
                .Value;
            host.Background.CloseBehavior = CloseBehavior.Background;
            var window = host.CreateWindow();
            var requested = false;
            host.Background.BackgroundRequested += () => requested = true;
            var visibleDuringHandler = false;
            var calls = 0;
            host.Background.BackgroundCloseRequested = _ =>
            {
                calls++;
                visibleDuringHandler = window.IsVisible;
                return ValueTask.FromResult(false);
            };
            window.Show();

            window.RequestClose();

            Assert.True(window.IsVisible);
            Assert.True(visibleDuringHandler);
            Assert.False(requested);
            Assert.Equal(1, calls);

            var decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Background.BackgroundCloseRequested = async _ =>
            {
                calls++;
                visibleDuringHandler = window.IsVisible;
                return await decision.Task;
            };
            window.RequestClose();
            Assert.True(window.IsVisible);
            Assert.Equal(2, calls);
            decision.SetResult(true);
            await WaitForAsync(() => !window.IsVisible);
            Assert.True(requested);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Quit_cancels_a_pending_background_close_confirmation()
    {
        await Headless.Dispatch(async () =>
        {
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(new FakeBackgroundService())))
                .Value;
            host.Background.CloseBehavior = CloseBehavior.Background;
            var window = host.CreateWindow();
            var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Background.BackgroundCloseRequested = async cancellationToken =>
            {
                started.TrySetResult(cancellationToken);
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return true;
            };
            window.Show();
            window.RequestClose();
            var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            Assert.True(token.CanBeCanceled);

            await window.QuitAsync();
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            Assert.True(token.IsCancellationRequested);
            Assert.False(window.NotificationsHost.IsBannerOpen);
            window.Close();
            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Background_close_confirmation_failure_and_quit_keep_the_window_visible()
    {
        await Headless.Dispatch(async () =>
        {
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(new FakeBackgroundService())))
                .Value;
            host.Background.CloseBehavior = CloseBehavior.Background;
            var window = host.CreateWindow();
            var requested = false;
            host.Background.BackgroundRequested += () => requested = true;
            host.Background.BackgroundCloseRequested = _ => throw new InvalidOperationException("denied");
            window.Show();

            window.RequestClose();

            Assert.True(window.IsVisible);
            Assert.False(requested);

            var confirmCalls = 0;
            host.Background.BackgroundCloseRequested = _ =>
            {
                confirmCalls++;
                return ValueTask.FromResult(false);
            };
            var quit = false;
            window.QuitRequested += () =>
            {
                quit = true;
                return ValueTask.CompletedTask;
            };

            await window.QuitAsync();

            Assert.True(quit);
            Assert.Equal(0, confirmCalls);
            Assert.True(window.IsVisible);
            window.Close();
            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Requesting_background_fills_the_parent_window_identity_and_honors_an_explicit_one()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService();
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            var window = host.CreateWindow();
            var controller = Assert.IsType<CoreHostBackground>(host.Background);
            controller.WindowIdentity = candidate =>
                ReferenceEquals(candidate, window) ? "x11:1A2B" : string.Empty;

            var filled = await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason"),
                TestContext.Current.CancellationToken);
            var explicitParent = await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason", ParentWindow: "x11:EXPLICIT"),
                TestContext.Current.CancellationToken);
            var whitespaceParent = await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason", ParentWindow: "  "),
                TestContext.Current.CancellationToken);
            controller.WindowIdentity = _ => string.Empty;
            var noIdentity = await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason"),
                TestContext.Current.CancellationToken);

            Assert.True(filled.IsSuccess);
            Assert.True(explicitParent.IsSuccess);
            Assert.True(whitespaceParent.IsSuccess);
            Assert.True(noIdentity.IsSuccess);
            Assert.Equal(
                ["x11:1A2B", "x11:EXPLICIT", "x11:1A2B", string.Empty],
                background.Requests.Select(request => request.ParentWindow));
            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task The_background_api_queries_capabilities_clears_status_and_uses_notifications()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService
            {
                Capabilities = new BackgroundCapabilities(
                    PortalAvailable: true,
                    PortalVersion: 2,
                    BackgroundSupported: true,
                    AutostartSupported: true,
                    StatusSupported: true,
                    TrayAvailable: false,
                    NotificationsAvailable: false),
            };
            var notifier = new FakeActionableNotifier { Available = true, NextNotificationId = 11 };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background, notifier))).Value;

            var capabilities = await host.Background.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
            Assert.True(capabilities.IsSuccess);
            Assert.True(capabilities.Value.PortalAvailable);
            Assert.Equal(2u, capabilities.Value.PortalVersion);
            Assert.True(capabilities.Value.StatusSupported);
            Assert.True(capabilities.Value.NotificationsAvailable);

            notifier.Available = false;
            var unavailable = await host.Background.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
            Assert.False(unavailable.Value.NotificationsAvailable);

            Assert.True((await host.Background.ClearStatusAsync(TestContext.Current.CancellationToken)).IsSuccess);
            Assert.Equal(1, background.ClearedStatusCount);

            var sent = await host.Background.NotifyAsync(
                new NotificationRequest(
                    "Title",
                    "Body",
                    [new NotificationAction("disconnect", "Disconnect")],
                    ReplaceId: 5),
                TestContext.Current.CancellationToken);
            Assert.True(sent.IsSuccess);
            Assert.Equal(11u, sent.Value);
            Assert.Equal([5u], notifier.ReplaceIds);
            Assert.True((await host.Background.CloseNotificationAsync(
                11,
                TestContext.Current.CancellationToken)).IsSuccess);
            Assert.Equal([11u], notifier.ClosedIds);

            var closed = new List<NotificationClosedEvent>();
            host.Background.NotificationClosed += closed.Add;
            notifier.RaiseClosed(new NotificationClosedEvent(11, 2));
            Assert.Equal([new NotificationClosedEvent(11, 2)], closed);

            Assert.True((await host.Background.RequestBackgroundAsync(
                new BackgroundRequest("reason", ParentWindow: "x11:ABC"),
                TestContext.Current.CancellationToken)).IsSuccess);
            Assert.Equal("x11:ABC", background.Requests[0].ParentWindow);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Tray_availability_refreshes_menu_and_default_activation()
    {
        await Headless.Dispatch(async () =>
        {
            var background = new FakeBackgroundService { TrayAvailable = false };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(background))).Value;
            var availability = new List<bool>();
            host.Background.TrayAvailabilityChanged += availability.Add;
            var activated = false;
            host.Background.TrayActivated += () => activated = true;
            host.CreateWindow();
            host.Background.ShowTray("First", new CommandSet([new AppCommand("open", "Open")]));
            var none = TrayIcon.GetIcons(Application.Current!);
            Assert.True(none is null || none.Count == 0);

            background.TrayAvailable = true;
            var refreshed = await host.Background.RefreshTrayAvailabilityAsync(
                TestContext.Current.CancellationToken);

            Assert.True(refreshed.IsSuccess);
            Assert.True(refreshed.Value);
            Assert.True(host.Background.IsTrayAvailable);
            Assert.Equal([true], availability);
            var icon = Assert.Single(TrayIcon.GetIcons(Application.Current!)!);
            Assert.Equal("First", icon.ToolTipText);

            host.Background.ShowTray(
                "Second",
                new CommandSet([new AppCommand("refresh", "Refresh"), new AppCommand("quit", "Quit")]));
            Assert.Equal("Second", icon.ToolTipText);
            var menu = Assert.IsType<NativeMenu>(icon.Menu);
            Assert.Equal(2, menu.Items.Count);
            icon.Command!.Execute(null);
            Assert.True(activated);

            background.TrayAvailable = false;
            var lost = await host.Background.RefreshTrayAvailabilityAsync(TestContext.Current.CancellationToken);
            Assert.True(lost.IsSuccess);
            Assert.False(lost.Value);
            Assert.Equal([true, false], availability);
            Assert.False(icon.IsVisible);

            background.TrayAvailable = true;
            var back = await host.Background.RefreshTrayAvailabilityAsync(TestContext.Current.CancellationToken);
            Assert.True(back.Value);
            Assert.Equal([true, false, true], availability);
            Assert.True(icon.IsVisible);

            host.Background.HideTray();
            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task The_host_notifier_keeps_plain_and_action_notifications_available()
    {
        await Headless.Dispatch(async () =>
        {
            var notifier = new FakeActionableNotifier
            {
                NotificationError = new CoreError(CoreErrorCodes.DbusUnavailable, "no bus"),
            };
            var host = CreateHost(platform: FakePlatform(new FakeBackgroundHostServices(
                new FakeBackgroundService(),
                notifier))).Value;

            await host.Notifier.NotifyAsync("Title", "Body", TestContext.Current.CancellationToken);
            Assert.Single(notifier.PlainNotifications);

            var actionable = Assert.IsAssignableFrom<IActionableNotifier>(host.Notifier);
            var result = await actionable.NotifyAsync(
                "Title",
                "Body",
                [new NotificationAction("disconnect", "Disconnect")],
                TestContext.Current.CancellationToken);
            Assert.True(result.IsFailure);
            Assert.Equal(CoreErrorCodes.DbusUnavailable, result.Error.Code);
            Assert.Single(notifier.Notifications);

            await host.ShutdownAsync();
        });
    }

    [Fact]
    public async Task Shutdown_restores_the_application_crash_handler()
    {
        await Headless.Dispatch(async () =>
        {
            var application = Assert.IsAssignableFrom<CoreApplication>(Application.Current);
            var previous = application.UnhandledExceptionHandler;

            var host = CreateHost().Value;
            host.Attach(application);
            Assert.NotSame(previous, application.UnhandledExceptionHandler);

            await host.ShutdownAsync();

            Assert.Same(previous, application.UnhandledExceptionHandler);
        });
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.True(condition());
    }

    private Result<CoreHost> CreateHost(
        string application = "host-test",
        bool singleInstance = false,
        CorePlatform? platform = null) =>
        CoreHost.Create(new CoreHostOptions(
            "core",
            application,
            SingleInstance: singleInstance,
            Platform: platform ?? Platform()));

    private CorePlatform Platform() => Platform(Environment());

    private CorePlatform Platform(XdgEnvironment environment) =>
        FakePlatform(environment, new FakeBackgroundHostServices(
            new FakeBackgroundService(),
            new FakeActionableNotifier()));

    private CorePlatform FakePlatform(ICoreHostServices services) =>
        FakePlatform(Environment(), services);

    private static CorePlatform FakePlatform(XdgEnvironment environment, ICoreHostServices services) =>
        new(new XdgPathResolver(environment), services);

    private XdgEnvironment Environment() =>
        new(
            _root,
            Path.Combine(_root, "config"),
            Path.Combine(_root, "state"),
            Path.Combine(_root, "data"),
            Path.Combine(_root, "cache"),
            Path.Combine(_root, "run"),
            null,
            null);
}
