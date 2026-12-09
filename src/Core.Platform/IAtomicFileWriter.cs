// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform;

public interface IAtomicFileWriter : IDisposable
{
    Stream Stream { get; }

    Result<bool> Commit();

    void Abort();
}
