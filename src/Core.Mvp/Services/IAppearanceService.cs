// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IAppearanceService : IService
{
    AppearanceSettings Current { get; }

    void ChooseTheme(ThemePreference theme);

    void ChooseAccent(string key);

    void SetRemember(bool remember);

    void Apply();
}
