// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Core.UI.Chrome;
using Core.UI.Hosting;
using Core.UI.Tray;
using Core.Diagnostics;
using Core.Execution;
using Core.Platform.Linux;
using Core.Mvp.Presenters;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.Mvp.Views;
using Core.Notifications;
using Core.Platform;
using Core.Primitives;
using Core.Results;
using Core.Security;
using Core.Serialization.Tables;
using Core.Serialization.Values;
using Core.Text;
using Core.Validation;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class ConsumerRecipeTests
{
    [Fact]
    public async Task The_screen_recipe_drives_a_passive_view()
    {
        await Headless.Dispatch(() =>
        {
            var view = new GreetingView();
            var presenter = new GreetingPresenter(view, new GreetingService());

            presenter.InitializeAsync().AsTask().GetAwaiter().GetResult();
            presenter.ActivateAsync().AsTask().GetAwaiter().GetResult();

            Assert.Equal("Hello, operator.", view.Greeting);
            Assert.False(view.IsBusy);
            Assert.Null(view.LastError);

            presenter.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });
    }

    [Fact]
    public async Task The_window_recipe_opens_a_screen_and_publishes_a_snapshot()
    {
        await Headless.Dispatch(() =>
        {
            var window = new GreetingWindow();
            var view = new GreetingView();

            window.OpenTab("greeting", "Greeting", view);
            window.SetSnapshot(new ShellSnapshot("Greeting", "the consumer recipe", view.Commands));

            Assert.Same(view, window.Active);
            Assert.Equal("Greeting", window.CurrentSnapshot?.Title);
        });
    }

    [Fact]
    public async Task The_presenter_recipe_opens_a_tab_and_uses_the_shell_services()
    {
        await Headless.Dispatch(() =>
        {
            var window = new GreetingWindow();
            var view = new GreetingView();
            var presenter = new GreetingPresenter(view, new GreetingService());

            window.Show();
            window.OpenTab("greeting", "Greeting", presenter);
            Assert.Same(view, window.Active);

            window.SetTabDirty("greeting", true);
            window.SetSnapshot(new ShellSnapshot("Greeting", "the presenter recipe", view.Commands)
            {
                IsDirty = true,
                Progress = 0.5,
            });

            Assert.True(window.CurrentSnapshot?.IsDirty);
            Assert.Equal(0.5, window.CurrentSnapshot?.Progress);
            Assert.NotNull(window.Prompts);
            Assert.NotNull(window.Folders);

            window.CloseTab("greeting");
            window.Close();
        });
    }

    [Fact]
    public async Task The_application_recipe_builds_and_takes_the_brand_accent()
    {
        var values = await Headless.Dispatch(() =>
        {
            var application = new GreetingApp();
            application.SetAccent(Color.Parse("#10B981"));

            return new
            {
                application.Name,
                Light = Resolve(application, "PrimaryBrush", ThemeVariant.Light),
                Dark = Resolve(application, "PrimaryBrush", ThemeVariant.Dark),
                LightOn = Resolve(application, "PrimaryForegroundBrush", ThemeVariant.Light),
                DarkOn = Resolve(application, "PrimaryForegroundBrush", ThemeVariant.Dark),
            };
        });

        Assert.Equal("core-recipe", values.Name);
        Assert.NotEqual(values.Light, values.Dark);
        Assert.True(Contrast(values.Light, values.LightOn) >= 4.5);
        Assert.True(Contrast(values.Dark, values.DarkOn) >= 4.5);
        Assert.NotNull(CoreAppBuilder.Configure<GreetingApp>("core-recipe"));
    }

    [Fact]
    public async Task The_background_recipe_opts_in_and_uses_the_host_port()
    {
        await Headless.Dispatch(async () =>
        {
            var root = Path.Combine(
                Path.GetTempPath(),
                string.Concat("core-bg-recipe-", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(root);

            try
            {
                var background = new FakeBackgroundService { TrayAvailable = false };
                var environment = new XdgEnvironment(
                    root,
                    Path.Combine(root, "config"),
                    Path.Combine(root, "state"),
                    Path.Combine(root, "data"),
                    Path.Combine(root, "cache"),
                    Path.Combine(root, "run"),
                    null,
                    null);
                var platform = new CorePlatform(
                    new XdgPathResolver(environment),
                    new FakeBackgroundHostServices(background, new FakeActionableNotifier()));
                var host = CoreHost.Create(new CoreHostOptions(
                    "core",
                    "background-recipe",
                    SingleInstance: false,
                    Platform: platform)).Value;
                host.Background.CloseBehavior = CloseBehavior.Background;
                host.Background.ShowTray("Mail Bell", new CommandSet([new AppCommand("open", "Open")]));
                var window = host.CreateWindow();
                window.Show();
                window.RequestClose();

                Assert.Equal(CloseBehavior.Background, window.CloseBehavior);
                Assert.False(host.Background.IsTrayAvailable);
                Assert.False(window.IsVisible);
                Assert.True((await host.Background.SetStatusAsync(
                    "Ready",
                    TestContext.Current.CancellationToken)).IsSuccess);
                Assert.Equal(["Ready"], background.StatusMessages);

                await host.ShutdownAsync();
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }
        });
    }

    [Fact]
    public void The_theme_recipe_names_the_shipped_includes()
    {
        var repositoryRoot = FindRepositoryRoot();
        var app = File.ReadAllText(Path.Combine(
            repositoryRoot, "tests", "Core.UI.Tests", "Fixtures", "App.axaml.txt"));

        string[] includes =
        [
            "avares://Core.UI/Themes/Tokens.axaml",
            "avares://Core.UI/Themes/Icons.axaml",
            "avares://Core.UI/Themes/Accents.axaml",
            "avares://Core.UI/Themes/Controls.axaml",
        ];

        foreach (var include in includes)
        {
            Assert.Contains(include, app, StringComparison.Ordinal);

            var authority = include["avares://".Length..].Split('/')[0];
            var path = Path.Combine(
                repositoryRoot, "src", authority,
                include["avares://".Length..][(authority.Length + 1)..].Replace('/', Path.DirectorySeparatorChar));

            Assert.True(File.Exists(path), $"{include} does not resolve to {path}.");
        }
    }

    [Fact]
    public async Task The_enterprise_module_recipe_builds_and_runs()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            string.Concat("core-recipe-", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(directory);
        File.SetUnixFileMode(
            directory,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        try
        {
            var table = new DataTable(
                "people",
                new DataSchema(
                [
                    new DataField("id", DataKind.Integer),
                    new DataField("name", DataKind.Text),
                ]));
            table.AddRow([DataValue.From(2L), DataValue.From("b")]);
            table.AddRow([DataValue.From(1L), DataValue.From("a")]);

            var sorted = new DataView(table).Sort(new SortKey("id"));
            Assert.True(sorted.IsSuccess);
            var visible = sorted.Value.FilterRows(index => table.Column(0).Integers[index] > 0);
            Assert.Equal(2, visible.Count);
            Assert.Equal(2, DataAggregates.CountNonNull(table.Column(0)));
            Assert.True(DataAggregates.Min(table.Column(0)).IsSuccess);
            Assert.True(DataJoin.Join(table, table, [new JoinKey("id", "id")]).IsSuccess);
            Assert.True(DataProjection.Select(table, ["id", "name"]).IsSuccess);

            var replacement = TextSearch.ReplaceAll("draft\n", "draft", "final", SearchOptions.Default);
            Assert.Equal("final\n", replacement.Text);

            var history = new UndoRedoHistory<string>();
            history.Record(replacement.Text);
            Assert.Equal("final\n", history.Undo("draft\n"));

            var store = new TextFileStore(16 * 1024 * 1024);
            var path = Path.Combine(directory, "document.txt");
            Assert.True(store.Write(path, replacement.Text, LineEnding.LineFeed).IsSuccess);
            Assert.Equal("final\n", store.Read(path).Value.Text);

            using (var logger = new RotatingFileLogger(Path.Combine(directory, "app.log")))
            {
                logger.Log(LogLevel.Information, "started");
            }

            using (var concreteJournal = new RotatingOperationJournal(Path.Combine(directory, "operations.log")))
            {
                IOperationJournal journal = concreteJournal;
                journal.Record("document.save", "saved");
            }

            using (var crash = new CrashLog(Path.Combine(directory, "crash.log")))
            {
                crash.Write(new InvalidOperationException("recipe"), "document.save");
            }

            Assert.Equal("~/a.txt", PathRedaction.ForMessage("/home/operator/a.txt", "/home/operator"));
            Assert.Equal("[redacted]", SecretText.From("secret").ToString());
            Assert.True(Validators.Port(51_820).IsSuccess);
            Assert.True(PathComponent.Validate("state").IsSuccess);
            Assert.Equal("one\\r\\nline", LogRedaction.SingleLine("one\r\nline"));

            var run = await new SystemProcessRunner()
                .RunAsync(new ProcessRequest("printf", ["ok"]), TestContext.Current.CancellationToken);
            Assert.True(run.IsSuccess);
            Assert.Equal("ok", run.Value.StandardOutput);

            var fake = new RecipeProcessRunner();
            ISystemLinkLauncher launcher = new SystemLinkLauncher(fake);
            Assert.True((await launcher.OpenAsync("https://example.org", TestContext.Current.CancellationToken)).IsSuccess);

            ISystemNotifier notifier = new NotifySendNotifier(fake);
            await notifier.NotifyAsync("Title", "Body", TestContext.Current.CancellationToken);

            using var single = new SingleInstanceLock(Path.Combine(directory, "instance.sock"));
            single.Activated += _ => { };
            single.ActivationRequested += () => { };
            Assert.Equal(65_536, SingleInstanceLock.MaxPayloadBytes);
            Assert.True(single.TryAcquire(Encoding.UTF8.GetBytes("document.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Color Resolve(Application application, string key, ThemeVariant variant)
    {
        if (application.TryFindResource(key, variant, out var value) && value is ISolidColorBrush brush)
        {
            return brush.Color;
        }

        throw new KeyNotFoundException(key);
    }

    private static double Contrast(Color first, Color second)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        static double Luminance(Color color) =>
            (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        var firstLuminance = Luminance(first);
        var secondLuminance = Luminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05)
            / (Math.Min(firstLuminance, secondLuminance) + 0.05);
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
            ?? throw new InvalidOperationException(
                "Core.slnx was not found above the test output directory.");
    }

    private sealed class GreetingView : ContentControl, IView
    {
        private readonly TextBlock _label = new();

        public GreetingView()
        {
            Content = _label;
        }

        public string? Greeting { get; private set; }

        public bool IsBusy { get; private set; }

        public CoreError? LastError { get; private set; }

        public CommandSet Commands { get; } = new([new AppCommand("greet", "Greet", IconKey: "IconAbout")]);

        public void ShowGreeting(string greeting)
        {
            Greeting = greeting;
            _label.Text = greeting;
        }

        public void SetBusy(bool busy)
        {
            IsBusy = busy;
        }

        public void ShowError(CoreError error)
        {
            LastError = error;
        }
    }

    private interface IGreetingService : IService
    {
        ValueTask<Result<string>> GreetAsync(CancellationToken cancellationToken);
    }

    private sealed class GreetingService : IGreetingService
    {
        public ValueTask<Result<string>> GreetAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(Result<string>.Success("Hello, operator."));
        }
    }

    private sealed class GreetingPresenter : PresenterBase<GreetingView>
    {
        private readonly IGreetingService _service;

        public GreetingPresenter(GreetingView view, IGreetingService service)
            : base(view)
        {
            _service = service;
        }

        protected override ValueTask OnActivateAsync(CancellationToken cancellationToken)
        {
            return RunGuardedAsync(_service.GreetAsync, View.ShowGreeting, cancellationToken);
        }
    }

    private sealed class GreetingWindow : CoreWindow
    {
        public GreetingWindow()
            : base(new TrayService(icon: null, activated: _ => { }))
        {
            Title = "Recipe";
        }
    }

    private sealed class RecipeProcessRunner : IProcessRunner
    {
        public Task<Result<ProcessResult>> RunAsync(
            ProcessRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<ProcessResult>.Success(new ProcessResult(0, string.Empty, string.Empty)));
    }

    private sealed class GreetingApp : CoreApplication
    {
        protected override string ApplicationId => "core-recipe";

        public override void Initialize()
        {
            base.Initialize();
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var window = new GreetingWindow();
                window.QuitRequested += async () =>
                {
                    await window.ShutdownAsync();
                    desktop.Shutdown();
                };
                desktop.MainWindow = window;
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
