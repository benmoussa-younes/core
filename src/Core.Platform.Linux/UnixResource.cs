// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public enum UnixResource
{
    Cpu = 0,

    FileSize = 1,

    Data = 2,

    Stack = 3,

    Core = 4,

    Processes = 6,

    NoFile = 7,

    MemLock = 8,

    AddressSpace = 9,
}
