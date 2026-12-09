// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform.Linux;

public sealed class LinuxMemoryMappingFactory : IMemoryMappingFactory
{
    public Result<IMemoryMapping> Open(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var opened = LinuxMemoryMapping.Open(path);

        if (opened.TryGetError(out var error))
        {
            return Result<IMemoryMapping>.Failure(error);
        }

        return Result<IMemoryMapping>.Success(opened.Value);
    }
}
