// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public interface IDirectoryReader : IDisposable
{
    bool TryRead(out DirectoryEntry entry);
}
