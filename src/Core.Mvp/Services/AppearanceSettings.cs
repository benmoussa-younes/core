// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public sealed record AppearanceSettings(
    ThemePreference Theme = ThemePreference.System,
    string? AccentKey = null,
    bool Remember = false)
{
    public static AppearanceSettings Default { get; } = new();
}
