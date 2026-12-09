// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public readonly struct XdgEnvironment
{
    public XdgEnvironment(
        string? homeDirectory,
        string? configHome,
        string? stateHome,
        string? dataHome,
        string? cacheHome,
        string? runtimeDirectory,
        string? configDirectories,
        string? dataDirectories)
    {
        HomeDirectory = homeDirectory;
        ConfigHome = configHome;
        StateHome = stateHome;
        DataHome = dataHome;
        CacheHome = cacheHome;
        RuntimeDirectory = runtimeDirectory;
        ConfigDirectories = configDirectories;
        DataDirectories = dataDirectories;
    }

    public string? HomeDirectory { get; }

    public string? ConfigHome { get; }

    public string? StateHome { get; }

    public string? DataHome { get; }

    public string? CacheHome { get; }

    public string? RuntimeDirectory { get; }

    public string? ConfigDirectories { get; }

    public string? DataDirectories { get; }
}
