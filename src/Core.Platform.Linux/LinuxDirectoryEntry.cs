// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public readonly struct LinuxDirectoryEntry
{
    public LinuxDirectoryEntry(string name, LinuxFileType type, bool isNameValidUtf8)
        : this(name, type, isNameValidUtf8, inode: 0)
    {
    }

    public LinuxDirectoryEntry(string name, LinuxFileType type, bool isNameValidUtf8, ulong inode)
    {
        Name = name;
        Type = type;
        IsNameValidUtf8 = isNameValidUtf8;
        Inode = inode;
    }

    public string Name { get; }

    public LinuxFileType Type { get; }

    public bool IsNameValidUtf8 { get; }

    public ulong Inode { get; }
}
