// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Presentation;

namespace Core.Mvp.Services;

public interface ITrayService
{
    bool IsAvailable => true;

    void Show(string toolTip, CommandSet menu);

    void Hide();
}
