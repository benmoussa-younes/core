// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Core.Mvp.Presentation;
using Core.Mvp.Services;
using Core.Platform.Linux;
using Core.UI.Chrome;
using Core.UI.Hosting;
using Core.UI.Showcase.Views;

namespace Core.UI.Showcase;

public partial class App : CoreApplication
{
    private CoreHost? _host;
    private CoreWindow? _window;
    private ShowcaseView? _view;
    private ThemeVariant _theme = ThemeVariant.Default;

    protected override string ApplicationId => "core-ui-showcase";

    public override void Initialize()
    {
        base.Initialize();
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();

        var arguments = Environment.GetCommandLineArgs();
        if (arguments.Contains("--light", StringComparer.Ordinal))
        {
            _theme = ThemeVariant.Light;
        }
        else if (arguments.Contains("--dark", StringComparer.Ordinal))
        {
            _theme = ThemeVariant.Dark;
        }

        RequestedThemeVariant = _theme;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && OperatingSystem.IsLinux())
        {
            var created = CoreHost.Create(new CoreHostOptions(
                "bitcrafts",
                "core-ui-showcase",
                SingleInstance: false,
                Platform: LinuxPlatform.Create(new XdgPathResolver())));
            if (created.IsFailure)
            {
                throw new InvalidOperationException(created.Error.Message);
            }

            _host = created.Value;
            if (!_host.TryStart())
            {
                _ = _host.ShutdownAsync();
                desktop.Shutdown();
                return;
            }

            _host.Attach(this);

            var window = _host.CreateWindow();
            _window = window;
            window.Title = "Core.UI Showcase";
            window.Width = 1120;
            window.Height = 820;
            window.MinWidth = 720;
            window.MinHeight = 520;
            window.CloseBehavior = CloseBehavior.Quit;

            _view = new ShowcaseView();
            window.Navigation.Push("Core.UI Showcase", "Verdant Signal", _view);
            window.CommandInvoked += (_, id) => OnCommand(id);
            window.SetApplicationMenu(ThemeCommands(_theme));

            ApplyTheme(_theme);

            desktop.MainWindow = window;
            _host.ActivationRequested += window.ShowWindow;
            _host.Activated += _ => window.ShowWindow();
            desktop.Exit += (_, _) =>
            {
                if (_host is { } host)
                {
                    _ = host.ShutdownAsync().AsTask();
                }
            };
        }
    }

    private void OnCommand(string id)
    {
        switch (id)
        {
            case "theme.system":
                ApplyTheme(ThemeVariant.Default);
                break;
            case "theme.light":
                ApplyTheme(ThemeVariant.Light);
                break;
            case "theme.dark":
                ApplyTheme(ThemeVariant.Dark);
                break;
            default:
                break;
        }
    }

    private void ApplyTheme(ThemeVariant variant)
    {
        _theme = variant;
        RequestedThemeVariant = variant;
        _view?.SetTheme(variant);
        _window?.SetSnapshot(new ShellSnapshot("Core.UI Showcase", "Verdant Signal", ThemeCommands(variant)));
    }

    private static CommandSet ThemeCommands(ThemeVariant variant) => new(
    [
        new AppCommand("theme.system", "System", "IconPalette", "Follow the system theme", IsChecked: variant == ThemeVariant.Default, Group: "theme"),
        new AppCommand("theme.light", "Light", "IconSun", "Use the light theme", IsChecked: variant == ThemeVariant.Light, Group: "theme"),
        new AppCommand("theme.dark", "Dark", "IconMoon", "Use the dark theme", IsChecked: variant == ThemeVariant.Dark, Group: "theme"),
    ]);
}
