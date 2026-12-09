// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.Platform;

internal static class StorageItemPaths
{
    public static string? File(Uri path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return IsLocal(path) ? path.LocalPath : null;
    }

    public static string? Folder(Uri path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!IsLocal(path))
        {
            return null;
        }

        var local = path.LocalPath;

        return string.IsNullOrEmpty(local) ? null : Path.TrimEndingDirectorySeparator(local);
    }

    private static bool IsLocal(Uri path) =>
        path is { IsAbsoluteUri: true, IsFile: true, IsUnc: false };
}
