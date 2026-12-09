// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.IO.Pipeline;

public readonly struct BlockPipelineOptions
{
    public const int MaximumThreads = 1024;

    public BlockPipelineOptions()
    {
    }

    public int InitialBlockSize { get; init; } = 32;

    public int MaximumBlockSize { get; init; } = 512;

    public int InFlightBlocksPerThread { get; init; } = 16;

    public static BlockPipelineOptions Default { get; } = new();
}
