// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public enum LinuxFileType : byte
{
    Unknown = 0,

    Fifo = 1,

    CharacterDevice = 2,

    Directory = 4,

    BlockDevice = 6,

    RegularFile = 8,

    SymbolicLink = 10,

    Socket = 12,
}
