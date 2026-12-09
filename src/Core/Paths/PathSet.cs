// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Paths;

public sealed class PathSet
{
    public PathSet(
        string configHome,
        string stateHome,
        string dataHome,
        string cacheHome,
        string? runtimeDirectory,
        IReadOnlyList<string> configDirectories,
        IReadOnlyList<string> dataDirectories)
    {
        ArgumentNullException.ThrowIfNull(configHome);
        ArgumentNullException.ThrowIfNull(stateHome);
        ArgumentNullException.ThrowIfNull(dataHome);
        ArgumentNullException.ThrowIfNull(cacheHome);
        ArgumentNullException.ThrowIfNull(configDirectories);
        ArgumentNullException.ThrowIfNull(dataDirectories);

        ConfigHome = configHome;
        StateHome = stateHome;
        DataHome = dataHome;
        CacheHome = cacheHome;
        RuntimeDirectory = runtimeDirectory;
        ConfigDirectories = configDirectories;
        DataDirectories = dataDirectories;
    }

    public string ConfigHome { get; }

    public string StateHome { get; }

    public string DataHome { get; }

    public string CacheHome { get; }

    public string? RuntimeDirectory { get; }

    public IReadOnlyList<string> ConfigDirectories { get; }

    public IReadOnlyList<string> DataDirectories { get; }
}
