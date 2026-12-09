// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Buffers.Binary;
using System.Text;
using System.Text.Unicode;


namespace Core.Platform.Linux;

internal static class DirectoryRecordParser
{
    internal const int HeaderSize = 19;

    private const int LengthOffset = 16;
    private const int TypeOffset = 18;
    private const int NameOffset = 19;

    internal static bool TryReadRecord(ReadOnlySpan<byte> block, ref int offset, out LinuxDirectoryEntry entry)
    {
        while (offset < block.Length)
        {
            var remaining = block.Length - offset;

            if (remaining < HeaderSize)
            {
                throw new IOException("Malformed directory record: the header is truncated.");
            }

            var recordLength = BinaryPrimitives.ReadUInt16LittleEndian(block[(offset + LengthOffset)..]);

            if (recordLength < HeaderSize)
            {
                throw new IOException("Malformed directory record: the length is below the header size.");
            }

            if (recordLength > remaining)
            {
                throw new IOException("Malformed directory record: the length exceeds the block.");
            }

            var type = (LinuxFileType)block[offset + TypeOffset];
            var inode = BinaryPrimitives.ReadUInt64LittleEndian(block[offset..]);
            var name = block.Slice(offset + NameOffset, recordLength - HeaderSize);
            offset += recordLength;

            var terminator = name.IndexOf((byte)0);

            if (terminator >= 0)
            {
                name = name[..terminator];
            }

            if (name.Length == 0 || name.SequenceEqual("."u8) || name.SequenceEqual(".."u8))
            {
                continue;
            }

            entry = new LinuxDirectoryEntry(Encoding.UTF8.GetString(name), type, Utf8.IsValid(name), inode);
            return true;
        }

        entry = default;
        return false;
    }
}
