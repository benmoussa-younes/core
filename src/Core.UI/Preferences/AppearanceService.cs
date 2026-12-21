// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Styling;
using Core.UI.Adwaita;
using Core.UI.Hosting;
using Core.Mvp.Services;

namespace Core.UI.Preferences;

public sealed class AppearanceService : IAppearanceService
{
    private readonly IAppearanceStore _store;
    private AppearanceSettings _current;

    public AppearanceService(IAppearanceStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
        _current = store.Load() ?? AppearanceSettings.Default;
    }

    public AppearanceSettings Current => _current;

    public void ChooseTheme(ThemePreference theme)
    {
        if (!Enum.IsDefined(theme))
        {
            throw new ArgumentOutOfRangeException(nameof(theme));
        }

        UiServices.Dispatcher.VerifyAccess();

        _current = _current with { Theme = theme };
        ApplyTheme();
        Persist();
    }

    public void ChooseAccent(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        if (AccentPalette.Find(key) is null)
        {
            throw new ArgumentException($"'{key}' is not in the accent palette.", nameof(key));
        }

        UiServices.Dispatcher.VerifyAccess();

        _current = _current with { AccentKey = key };
        ApplyAccent(key);
        Persist();
    }

    public void SetRemember(bool remember)
    {
        UiServices.Dispatcher.VerifyAccess();

        _current = _current with { Remember = remember };

        if (remember)
        {
            TrySave();
        }
        else
        {
            _store.Clear();
        }
    }

    public void Apply()
    {
        UiServices.Dispatcher.VerifyAccess();

        ApplyTheme();
        ApplyAccent(
            _current.AccentKey is { Length: > 0 } key && AccentPalette.Find(key) is not null
                ? key
                : "AccentEmerald");
    }

    private void Persist()
    {
        if (_current.Remember)
        {
            TrySave();
        }
    }

    private void TrySave()
    {
        try
        {
            _store.Save(_current);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void ApplyTheme()
    {
        if (Application.Current is CoreApplication application)
        {
            application.ApplyThemePreference(_current.Theme);
            return;
        }

        if (Application.Current is { } current)
        {
            current.RequestedThemeVariant = _current.Theme switch
            {
                ThemePreference.Light => ThemeVariant.Light,
                ThemePreference.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default,
            };
        }
    }

    private static void ApplyAccent(string key)
    {
        if (Application.Current is CoreApplication application)
        {
            application.ApplyAccent(key);
        }
    }
}
