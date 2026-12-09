// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Paths;
using Core.Results;

namespace Core.Platform.Linux;

public sealed class XdgPathResolver : Core.Platform.IPathResolver
{
    private readonly XdgEnvironment? _environment;

    public XdgPathResolver()
    {
    }

    public XdgPathResolver(XdgEnvironment environment)
    {
        _environment = environment;
    }

    public Result<PathSet> Resolve()
    {
        return _environment is { } environment
            ? XdgDirectories.Create(environment)
            : XdgDirectories.FromEnvironment();
    }
}
