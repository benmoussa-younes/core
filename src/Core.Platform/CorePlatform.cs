// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public sealed class CorePlatform
{
    public CorePlatform(IPathResolver paths, ICoreHostServices? hostServices = null)
    {
        ArgumentNullException.ThrowIfNull(paths);

        Paths = paths;
        HostServices = hostServices;
    }

    public IPathResolver Paths { get; }

    public ICoreHostServices? HostServices { get; }

    public IBackgroundService? Background =>
        HostServices is IBackgroundHostServices background ? background.Background : null;
}
