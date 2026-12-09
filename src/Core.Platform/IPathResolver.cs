// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Paths;
using Core.Results;

namespace Core.Platform;

public interface IPathResolver
{
    Result<PathSet> Resolve();
}
