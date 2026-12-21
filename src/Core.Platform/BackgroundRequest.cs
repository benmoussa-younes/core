// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public sealed record BackgroundRequest(
    string Reason,
    bool Autostart = false,
    string ParentWindow = "",
    string? HandleToken = null,
    TimeSpan? ResponseTimeout = null);
