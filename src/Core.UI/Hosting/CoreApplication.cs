// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Core.Diagnostics;
using Core.Primitives;
using Core.Security;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Core.UI.Adwaita;
using Core.UI.Themes;
using Core.Mvp.Services;

namespace Core.UI.Hosting;

public abstract class CoreApplication : Application
{
    private static int _unhandledWired;

    private FluentTheme? _fluentTheme;

    protected CoreApplication()
    {
        Name = ApplicationId;
    }

    public Action<Exception>? UnhandledExceptionHandler { get; set; }

    public CoreDiagnostics? Diagnostics { get; set; }

    protected abstract string ApplicationId { get; }

    protected virtual ThemeOptions? ThemeOverrides => null;

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Default;
        _fluentTheme = VerdantFluentTheme.Create();
        Styles.Add(_fluentTheme);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        RequestedThemeVariant = StartupVariant(PlatformSettings?.GetColorValues().ThemeVariant);
        EnsureSharedTheme();
        ApplyThemeOverrides(ThemeOverrides);
        WireUnhandledExceptions();

        base.OnFrameworkInitializationCompleted();
    }

    private void EnsureSharedTheme()
    {
        if (!this.TryFindResource("PageBrush", ThemeVariant.Light, out _))
        {
            Resources.MergedDictionaries.Add(new VerdantResources());
        }

        var controlsUri = new Uri("avares://Core.UI/Themes/Controls.axaml");
        var hasControls = Styles.OfType<VerdantStyles>().Any() ||
            Styles
                .OfType<StyleInclude>()
                .Any(include => string.Equals(include.Source?.ToString(), controlsUri.ToString(), StringComparison.Ordinal));
        if (!hasControls)
        {
            var index = 0;
            for (var position = 0; position < Styles.Count; position++)
            {
                if (Styles[position] is FluentTheme)
                {
                    index = position + 1;
                    break;
                }
            }

            Styles.Insert(index, new VerdantStyles());
        }
    }

    public void ReportUnhandledException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        try
        {
            if (UnhandledExceptionHandler is { } handler)
            {
                handler(exception);
                return;
            }

            if (Diagnostics is { } diagnostics)
            {
                diagnostics.Report(exception);
                return;
            }

            Console.Error.WriteLine(
                LogRedaction.SingleLine(
                    PathRedaction.Scrub(SecretRedaction.Scrub(exception.ToString())), 2_048));
        }
        catch (Exception reportFailure)
        {
            TryWriteReportFailure(exception, reportFailure);
        }
    }

    private static void TryWriteReportFailure(Exception original, Exception reportFailure)
    {
        try
        {
            Console.Error.WriteLine(
                LogRedaction.SingleLine(
                    string.Concat(
                        "unhandled exception could not be reported (",
                        reportFailure.GetType().Name,
                        "); original failure: ",
                        original.GetType().Name),
                    512));
        }
        catch (Exception)
        {
        }
    }

    public void ApplyAccent(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        if (AccentPalette.Find(key) is null)
        {
            throw new ArgumentException($"'{key}' is not in the accent palette.", nameof(key));
        }

        SetAccent(ThemeResources.ResolveColor(key));
    }

    internal static ThemeVariant StartupVariant(PlatformThemeVariant? platformVariant) =>
        platformVariant is null ? ThemeVariant.Dark : ThemeVariant.Default;

    public void ApplyThemePreference(ThemePreference preference)
    {
        RequestedThemeVariant = ResolveVariant(
            preference,
            PlatformSettings?.GetColorValues().ThemeVariant);
    }

    internal static ThemeVariant ResolveVariant(
        ThemePreference preference,
        PlatformThemeVariant? platformVariant) =>
        preference switch
        {
            ThemePreference.Light => ThemeVariant.Light,
            ThemePreference.Dark => ThemeVariant.Dark,
            _ => StartupVariant(platformVariant),
        };

    public void SetAccent(Color accent)
    {
        var onAccent = ContrastRatio(accent, Colors.Black) >= ContrastRatio(accent, Colors.White)
            ? Colors.Black
            : Colors.White;

        Resources["PrimaryBrush"] = new SolidColorBrush(accent);
        Resources["PrimaryForegroundBrush"] = new SolidColorBrush(onAccent);
        Resources["AccentBrush"] = new SolidColorBrush(accent);
        Resources["OnAccentBrush"] = new SolidColorBrush(onAccent);
        Resources["FocusBrush"] = new SolidColorBrush(accent);
        Resources["HoverBrush"] = new SolidColorBrush(Color.FromArgb(0x1A, accent.R, accent.G, accent.B));
        Resources["SelectedBrush"] = new SolidColorBrush(Color.FromArgb(0x40, accent.R, accent.G, accent.B));

        if (_fluentTheme is not null)
        {
            foreach (var palette in _fluentTheme.Palettes.Values)
            {
                palette.Accent = accent;
            }
        }
    }

    private static void WireUnhandledExceptions()
    {
        if (Interlocked.Exchange(ref _unhandledWired, 1) == 1)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        Dispatcher.UIThread.UnhandledException += OnDispatcherUnhandledException;
    }

    internal static void OnDispatcherUnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (Application.Current is CoreApplication application)
        {
            application.ReportUnhandledException(e.Exception);

            e.Handled = true;
        }
    }

    internal static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception && Application.Current is CoreApplication application)
        {
            application.ReportUnhandledException(exception);
        }
    }

    internal static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();

        if (Application.Current is CoreApplication application)
        {
            application.ReportUnhandledException(e.Exception);
        }
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045
                ? value / 12.92
                : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear(color.R))
            + (0.7152 * Linear(color.G))
            + (0.0722 * Linear(color.B));
    }

    private static double ContrastRatio(Color first, Color second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);

        return (Math.Max(firstLuminance, secondLuminance) + 0.05)
            / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private void ApplyThemeOverrides(ThemeOptions? options)
    {
        if (options is null)
        {
            return;
        }

        if (options.UiFont is { } font)
        {
            Resources["FontFamily"] = font;
        }

        if (options.MonospaceFont is { } mono)
        {
            Resources["MonospaceFont"] = mono;
        }

        if (options.BaseFontSize is { } size)
        {
            Resources["FontSize"] = size;
        }
    }
}
