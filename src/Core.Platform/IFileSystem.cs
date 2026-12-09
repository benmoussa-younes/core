// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Microsoft.Win32.SafeHandles;

namespace Core.Platform;

public interface IFileSystem
{
    bool TryStat(string path, out FileStatus status);

    bool TryAccess(string path, FileAccessMode mode);

    bool TryOpenDirectory(string path, out IDirectoryHandle? handle);

    bool TryOpenRead(string path, bool noFollow, out SafeFileHandle? handle);

    bool TryStatDescriptor(SafeFileHandle handle, out FileStatus status);

    bool TrySyncDirectory(string path);
}
