// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IAppearanceStore
{
    AppearanceSettings? Load();

    void Save(AppearanceSettings settings);

    void Clear();
}
