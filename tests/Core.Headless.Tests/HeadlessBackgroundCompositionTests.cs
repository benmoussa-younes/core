// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Diagnostics;
using Core.Execution;
using Core.Notifications;
using Core.Paths;
using Core.Platform;
using Core.Platform.Linux;
using Core.Results;

namespace Core.Headless.Tests;

public sealed class HeadlessBackgroundCompositionTests
{
    [Fact]
    public void The_project_references_no_avalonia_or_core_ui_assembly()
    {
        var root = FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(
            root,
            "tests",
            "Core.Headless.Tests",
            "Core.Headless.Tests.csproj"));

        Assert.DoesNotContain("Avalonia", project, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Core.UI", project, StringComparison.Ordinal);
    }

    [Fact]
    public void The_linux_adapter_composes_with_only_core_platform_assemblies()
    {
        using var services = new LinuxCoreHostServices();
        Assert.IsAssignableFrom<IBackgroundHostServices>(services);
        Assert.NotNull(services.Background);
        using var notifier = Assert.IsAssignableFrom<IDisposable>(services.CreateNotifier("Headless Test"));
        Assert.IsAssignableFrom<IActionableNotifier>(notifier);
        Assert.IsNotType<NotifySendNotifier>(notifier);
        Assert.Equal("default", NotificationAction.DefaultId);
    }

    [Fact]
    public async Task A_fake_background_port_is_usable_without_a_ui()
    {
        var fake = new FakeBackgroundService();
        var host = new FakeHostServices(fake);
        var platform = new CorePlatform(new FakePathResolver(), host);

        Assert.Same(fake, platform.Background);
        var tray = await platform.Background!.IsTrayAvailableAsync(TestContext.Current.CancellationToken);
        Assert.True(tray.IsSuccess);
        Assert.True(tray.Value);
        var status = await platform.Background!.SetStatusAsync("Headless ready", TestContext.Current.CancellationToken);
        Assert.True(status.IsSuccess);
        Assert.Equal(["Headless ready"], fake.Statuses);

        var capabilities = await platform.Background!.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
        Assert.True(capabilities.IsSuccess);
        Assert.True(capabilities.Value.PortalAvailable);
        Assert.True(capabilities.Value.StatusSupported);
        var cleared = await platform.Background!.ClearStatusAsync(TestContext.Current.CancellationToken);
        Assert.True(cleared.IsSuccess);
        Assert.Equal(1, fake.ClearedStatusCount);

        fake.StatusResult = Result<bool>.Failure(new CoreError(CoreErrorCodes.DbusUnavailable, "no bus"));
        var failed = await platform.Background!.SetStatusAsync("Headless blocked", TestContext.Current.CancellationToken);
        Assert.True(failed.IsFailure);
        Assert.Equal(CoreErrorCodes.DbusUnavailable, failed.Error.Code);

        var plain = new CorePlatform(new FakePathResolver());
        Assert.Null(plain.Background);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "Core.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Core.slnx was not found above the test output directory.");
    }

    private sealed class FakeBackgroundService : IBackgroundService
    {
        public List<string> Statuses { get; } = [];

        public Result<bool> StatusResult { get; set; } = Result<bool>.Success(true);

        public int ClearedStatusCount { get; private set; }

        public ValueTask<Result<bool>> IsTrayAvailableAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Result<bool>.Success(true));

        public ValueTask<Result<BackgroundCapabilities>> GetCapabilitiesAsync(
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Result<BackgroundCapabilities>.Success(new BackgroundCapabilities(
                PortalAvailable: true,
                PortalVersion: 2,
                BackgroundSupported: true,
                AutostartSupported: true,
                StatusSupported: true,
                TrayAvailable: true,
                NotificationsAvailable: true)));

        public ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
            BackgroundRequest request,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Result<BackgroundRequestResult>.Success(new(true, request.Autostart)));

        public ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default)
        {
            Statuses.Add(message);
            return ValueTask.FromResult(StatusResult);
        }

        public ValueTask<Result<bool>> ClearStatusAsync(CancellationToken cancellationToken = default)
        {
            ClearedStatusCount++;
            return ValueTask.FromResult(StatusResult);
        }

        public void Dispose()
        {
        }
    }

    private sealed class FakeHostServices : ICoreHostServices, IBackgroundHostServices
    {
        public FakeHostServices(IBackgroundService background)
        {
            Background = background;
        }

        public IBackgroundService Background { get; }

        public IProcessRunner Processes => throw new NotSupportedException();

        public ISystemLinkLauncher Links => throw new NotSupportedException();

        public IApplicationLogger CreateLogger(string path, long maxBytes, int retainedFiles) =>
            throw new NotSupportedException();

        public IOperationJournal CreateJournal(string path, long maxBytes, int retainedFiles) =>
            throw new NotSupportedException();

        public ICrashLog CreateCrashLog(string path, long maxBytes, int retainedFiles, int maximumLines) =>
            throw new NotSupportedException();

        public ISingleInstance CreateSingleInstance(string socketPath) => throw new NotSupportedException();

        public ISystemNotifier CreateNotifier(string application) => throw new NotSupportedException();

        public void PrepareStateDirectory(string path)
        {
        }
    }

    private sealed class FakePathResolver : IPathResolver
    {
        public Result<PathSet> Resolve() =>
            Result<PathSet>.Failure(new CoreError("test.unsupported", "Headless test resolver."));
    }
}
