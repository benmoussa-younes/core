// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public readonly struct FileStatus
{
    public FileStatus(
        FileType type,
        long size,
        long mtimeNanoseconds,
        ulong device,
        ulong inode,
        uint mode,
        uint ownerUserId,
        uint ownerGroupId)
    {
        Type = type;
        Size = size;
        MtimeNanoseconds = mtimeNanoseconds;
        Device = device;
        Inode = inode;
        Mode = mode;
        OwnerUserId = ownerUserId;
        OwnerGroupId = ownerGroupId;
    }

    public FileType Type { get; }

    public long Size { get; }

    public long MtimeNanoseconds { get; }

    public ulong Device { get; }

    public ulong Inode { get; }

    public uint Mode { get; }

    public uint OwnerUserId { get; }

    public uint OwnerGroupId { get; }
}
