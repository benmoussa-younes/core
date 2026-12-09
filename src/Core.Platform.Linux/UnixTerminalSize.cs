// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public readonly record struct UnixTerminalSize(
    ushort Rows,
    ushort Columns,
    ushort XPixels = 0,
    ushort YPixels = 0);
