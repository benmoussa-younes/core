// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public interface ISingleInstance : IDisposable
{
    event Action<ReadOnlyMemory<byte>>? Activated;

    bool TryAcquire();
}
