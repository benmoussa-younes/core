// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public interface IDirectoryHandle : IDisposable
{
    bool TryGetStatus(out FileStatus status);

    IDirectoryReader Enumerate();

    bool TryOpenDirectory(ReadOnlySpan<byte> name, bool followSymbolicLinks, out IDirectoryHandle? handle);

    bool TryStatAt(ReadOnlySpan<byte> name, bool followSymbolicLinks, out FileStatus status);
}
