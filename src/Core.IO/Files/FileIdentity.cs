// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.IO.Files;

public readonly record struct FileIdentity(ulong Device, ulong Inode)
{
    public static FileIdentity Unknown => default;

    public bool IsKnown => Inode != 0;
}
