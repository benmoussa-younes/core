// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Core.UI.Hosting;
using Core.UI.Showcase.Views;

namespace Core.UI.Showcase;

public partial class App : CoreApplication
{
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
            RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        }
        else if (arguments.Contains("--dark", StringComparer.Ordinal))
        {
            RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Window
            {
                Title = "Core.UI Showcase — Verdant Signal",
                Width = 1080,
                Height = 760,
                MinWidth = 720,
                MinHeight = 520,
                Content = new ShowcaseView(),
            };
        }
    }
}
