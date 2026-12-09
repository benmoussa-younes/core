// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public readonly struct DirectoryEntry
{
    public DirectoryEntry(string name, FileType type, bool isNameValidUtf8, ulong inode)
    {
        ArgumentNullException.ThrowIfNull(name);

        Name = name;
        Type = type;
        IsNameValidUtf8 = isNameValidUtf8;
        Inode = inode;
    }

    public string Name { get; }

    public FileType Type { get; }

    public bool IsNameValidUtf8 { get; }

    public ulong Inode { get; }
}
