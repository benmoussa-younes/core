// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public enum WorkPartition
{
    StaticChunks = 0,

    ClaimOne = 1,

    ClaimChunk = 2,
}
