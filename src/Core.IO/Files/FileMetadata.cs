// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform;

namespace Core.IO.Files;

public readonly struct FileMetadata
{
    public FileMetadata(long size, long mtimeNanoseconds, ulong device, ulong inode, FileType type)
    {
        Size = size;
        MtimeNanoseconds = mtimeNanoseconds;
        Device = device;
        Inode = inode;
        Type = type;
    }

    public long Size { get; }

    public long MtimeNanoseconds { get; }

    public ulong Device { get; }

    public ulong Inode { get; }

    public FileType Type { get; }
}
