// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public interface IMemoryMapping : IDisposable
{
    long Length { get; }

    ReadOnlySpan<byte> Slice(long offset, int length);
}
