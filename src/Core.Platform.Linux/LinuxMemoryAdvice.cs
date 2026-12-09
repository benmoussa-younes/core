// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public enum LinuxMemoryAdvice
{
    Normal = 0,

    Random = 1,

    Sequential = 2,

    WillNeed = 3,

    DoNotNeed = 4,
}
