// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public enum LinuxAccessMode
{
    Exists = 0,

    Execute = 1,

    Write = 2,

    Read = 4,
}
