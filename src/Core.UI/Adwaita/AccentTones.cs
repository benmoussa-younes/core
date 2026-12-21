// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;

namespace Core.UI.Adwaita;

internal sealed record AccentTones(
    Color Accent,
    Color Strong,
    Color Text,
    Color Wash,
    Color OnAccent,
    Color Hover,
    Color Selection);
