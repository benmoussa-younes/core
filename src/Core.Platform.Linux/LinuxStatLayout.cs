// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers.Binary;
using System.Runtime.InteropServices;


namespace Core.Platform.Linux;

internal static class LinuxStatLayout
{
    private const ushort PermissionMask = 0x0FFF;

    internal const int StatxSize = 256;

    internal const int StatBufferSize = 256;

    internal const int StatxUserIdOffset = 20;
    internal const int StatxGroupIdOffset = 24;
    internal const int StatxModeOffset = 28;
    internal const int StatxInodeOffset = 32;
    internal const int StatxSizeOffset = 40;
    internal const int StatxMtimeSecondsOffset = 112;
    internal const int StatxMtimeNanosecondsOffset = 120;
    internal const int StatxDeviceMajorOffset = 136;
    internal const int StatxDeviceMinorOffset = 140;

    internal const int StatDeviceOffset = 0;
    internal const int StatInodeOffset = 8;
    internal const int StatSizeOffset = 48;
    internal const int StatMtimeSecondsOffset = 88;
    internal const int StatMtimeNanosecondsOffset = 96;

    private const ushort ModeTypeMask = 0xF000;
    private const ushort ModeFifo = 0x1000;
    private const ushort ModeCharacterDevice = 0x2000;
    private const ushort ModeDirectory = 0x4000;
    private const ushort ModeBlockDevice = 0x6000;
    private const ushort ModeRegularFile = 0x8000;
    private const ushort ModeSymbolicLink = 0xA000;
    private const ushort ModeSocket = 0xC000;

    internal readonly record struct StatFieldOffsets(int Mode, int UserId, int GroupId);

    internal static bool TryGetStatFieldOffsets(Architecture architecture, out StatFieldOffsets offsets)
    {
        switch (architecture)
        {
            case Architecture.X64:
                offsets = new StatFieldOffsets(Mode: 24, UserId: 28, GroupId: 32);
                return true;

            case Architecture.Arm64:
                offsets = new StatFieldOffsets(Mode: 16, UserId: 24, GroupId: 28);
                return true;

            default:
                offsets = default;
                return false;
        }
    }

    internal static LinuxFileStatus ParseStatx(ReadOnlySpan<byte> buffer)
    {
        var userId = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatxUserIdOffset..]);
        var groupId = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatxGroupIdOffset..]);
        var mode = BinaryPrimitives.ReadUInt16LittleEndian(buffer[StatxModeOffset..]);
        var inode = BinaryPrimitives.ReadUInt64LittleEndian(buffer[StatxInodeOffset..]);
        var size = BinaryPrimitives.ReadInt64LittleEndian(buffer[StatxSizeOffset..]);
        var seconds = BinaryPrimitives.ReadInt64LittleEndian(buffer[StatxMtimeSecondsOffset..]);
        var nanoseconds = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatxMtimeNanosecondsOffset..]);
        var deviceMajor = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatxDeviceMajorOffset..]);
        var deviceMinor = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatxDeviceMinorOffset..]);

        return new LinuxFileStatus(
            FileTypeFromMode(mode),
            size,
            ToUnixNanoseconds(seconds, nanoseconds),
            MakeDevice(deviceMajor, deviceMinor),
            inode,
            userId,
            groupId,
            (uint)(mode & PermissionMask));
    }

    internal static bool TryParseStatx(ReadOnlySpan<byte> buffer, out LinuxFileStatus status)
    {
        try
        {
            status = ParseStatx(buffer);
            return true;
        }
        catch (OverflowException)
        {
            status = default;
            return false;
        }
    }

    internal static bool TryParseStat(ReadOnlySpan<byte> buffer, Architecture architecture, out LinuxFileStatus status)
    {
        if (!TryGetStatFieldOffsets(architecture, out var offsets))
        {
            status = default;
            return false;
        }

        var mode = (ushort)BinaryPrimitives.ReadUInt32LittleEndian(buffer[offsets.Mode..]);
        var userId = BinaryPrimitives.ReadUInt32LittleEndian(buffer[offsets.UserId..]);
        var groupId = BinaryPrimitives.ReadUInt32LittleEndian(buffer[offsets.GroupId..]);
        var inode = BinaryPrimitives.ReadUInt64LittleEndian(buffer[StatInodeOffset..]);
        var size = BinaryPrimitives.ReadInt64LittleEndian(buffer[StatSizeOffset..]);
        var seconds = BinaryPrimitives.ReadInt64LittleEndian(buffer[StatMtimeSecondsOffset..]);
        var nanoseconds = BinaryPrimitives.ReadUInt32LittleEndian(buffer[StatMtimeNanosecondsOffset..]);
        var rawDevice = BinaryPrimitives.ReadUInt64LittleEndian(buffer[StatDeviceOffset..]);

        if (!TryToUnixNanoseconds(seconds, nanoseconds, out var mtime))
        {
            status = default;
            return false;
        }

        status = new LinuxFileStatus(
            FileTypeFromMode(mode),
            size,
            mtime,
            MakeDevice(DeviceMajor(rawDevice), DeviceMinor(rawDevice)),
            inode,
            userId,
            groupId,
            (uint)(mode & PermissionMask));

        return true;
    }

    internal static LinuxFileType FileTypeFromMode(ushort mode)
    {
        return (ushort)(mode & ModeTypeMask) switch
        {
            ModeFifo => LinuxFileType.Fifo,
            ModeCharacterDevice => LinuxFileType.CharacterDevice,
            ModeDirectory => LinuxFileType.Directory,
            ModeBlockDevice => LinuxFileType.BlockDevice,
            ModeRegularFile => LinuxFileType.RegularFile,
            ModeSymbolicLink => LinuxFileType.SymbolicLink,
            ModeSocket => LinuxFileType.Socket,
            _ => LinuxFileType.Unknown,
        };
    }

    internal static ulong MakeDevice(uint major, uint minor)
    {
        return ((ulong)major << 32) | minor;
    }

    internal static uint DeviceMajor(ulong device)
    {
        return (uint)(((device >> 8) & 0xFFFUL) | ((device >> 32) & ~0xFFFUL));
    }

    internal static uint DeviceMinor(ulong device)
    {
        return (uint)((device & 0xFFUL) | ((device >> 12) & ~0xFFUL));
    }

    internal static long ToUnixNanoseconds(long seconds, uint nanoseconds)
    {
        return checked((seconds * 1_000_000_000L) + nanoseconds);
    }

    internal static bool TryToUnixNanoseconds(long seconds, uint nanoseconds, out long value)
    {
        try
        {
            value = ToUnixNanoseconds(seconds, nanoseconds);
            return true;
        }
        catch (OverflowException)
        {
            value = 0;
            return false;
        }
    }
}
