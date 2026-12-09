// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public readonly struct LinuxFileStatus
{
    public LinuxFileStatus(
        LinuxFileType type,
        long size,
        long mtimeNanoseconds,
        ulong device,
        ulong inode,
        uint ownerUserId,
        uint ownerGroupId,
        uint mode)
    {
        Type = type;
        Size = size;
        MtimeNanoseconds = mtimeNanoseconds;
        Device = device;
        Inode = inode;
        OwnerUserId = ownerUserId;
        OwnerGroupId = ownerGroupId;
        Mode = mode;
    }

    public LinuxFileType Type { get; }

    public long Size { get; }

    public long MtimeNanoseconds { get; }

    public ulong Device { get; }

    public ulong Inode { get; }

    public uint OwnerUserId { get; }

    public uint OwnerGroupId { get; }

    public uint Mode { get; }
}
