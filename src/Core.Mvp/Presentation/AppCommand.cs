// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Presentation;

public sealed record AppCommand(
    string Id,
    string Label,
    string? IconKey = null,
    string? ToolTip = null,
    string? Shortcut = null,
    bool IsEnabled = true,
    bool IsChecked = false,
    string Group = "");
