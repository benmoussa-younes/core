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

        var light = AccentTone.ForLight(ThemeResources.ResolveColor(key, ThemeVariant.Light));
        var dark = AccentTone.ForDark(ThemeResources.ResolveColor(key, ThemeVariant.Dark));
        ApplyAccentTones(light, dark);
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
        var light = AccentTone.ForLight(accent);
        var dark = AccentTone.ForDark(accent);
        ApplyAccentTones(light, dark);
    }

    private void ApplyAccentTones(AccentTones light, AccentTones dark)
    {
        var lightResources = AccentResources(ThemeVariant.Light);
        var darkResources = AccentResources(ThemeVariant.Dark);
        ApplyAccentResources(lightResources, light, dark.Accent);
        ApplyAccentResources(darkResources, dark, dark.Accent);
        VerdantFluentTheme.Apply(_fluentTheme, light, dark);
    }

    private ResourceDictionary AccentResources(ThemeVariant variant)
    {
        if (Resources.ThemeDictionaries.TryGetValue(variant, out var provider) &&
            provider is ResourceDictionary existing)
        {
            return existing;
        }

        var created = new ResourceDictionary();
        Resources.ThemeDictionaries[variant] = created;
        return created;
    }

    private static void ApplyAccentResources(ResourceDictionary resources, AccentTones tones, Color codeAccent)
    {
        SetBrush(resources, "AccentBrush", tones.Accent);
        SetBrush(resources, "AccentStrongBrush", tones.Strong);
        SetBrush(resources, "AccentWashBrush", tones.Wash);
        SetBrush(resources, "OnAccentBrush", tones.OnAccent);
        SetBrush(resources, "FocusBrush", tones.Accent);
        SetBrush(resources, "HoverBrush", tones.Hover);
        SetBrush(resources, "SelectionBrush", tones.Selection);
        SetBrush(resources, "PrimaryBrush", tones.Accent);
        SetBrush(resources, "PrimaryForegroundBrush", tones.OnAccent);
        SetBrush(resources, "AccentTextBrush", tones.Text);
        SetBrush(resources, "HighlightBrush", tones.Wash);
        SetBrush(resources, "SelectedBrush", tones.Selection);
        SetBrush(resources, "CodeAccentBrush", codeAccent);
        SetBrush(resources, "DatePickerButtonBackground", tones.Wash);
        SetBrush(resources, "DatePickerButtonBackgroundPointerOver", tones.Hover);
        SetBrush(resources, "DatePickerButtonBackgroundPressed", tones.Selection);
        SetBrush(resources, "DatePickerFlyoutPresenterHighlightFill", tones.Selection);
        SetBrush(resources, "TimePickerButtonBackground", tones.Wash);
        SetBrush(resources, "TimePickerButtonBackgroundPointerOver", tones.Hover);
        SetBrush(resources, "TimePickerButtonBackgroundPressed", tones.Selection);
        SetBrush(resources, "TimePickerFlyoutPresenterHighlightFill", tones.Selection);
        SetBrush(resources, "ScrollBarTrackFillPointerOver", tones.Wash);
        SetBrush(resources, "ScrollBarButtonBackgroundPointerOver", tones.Wash);
        SetBrush(resources, "ScrollBarButtonBackgroundPressed", tones.Selection);
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color) =>
        resources[key] = new SolidColorBrush(color);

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
