// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.Adwaita;

public static class AccentPalette
{
    public static IReadOnlyList<AccentDefinition> Catalog { get; } =
    [
        new("AccentEmerald", "Emerald"),
        new("AccentBlue", "Blue"),
        new("AccentViolet", "Violet"),
        new("AccentAmber", "Amber"),
        new("AccentRose", "Rose"),
        new("AccentCyan", "Cyan"),
    ];

    public static AccentDefinition? Find(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        foreach (var definition in Catalog)
        {
            if (string.Equals(definition.Key, key, StringComparison.Ordinal))
            {
                return definition;
            }
        }

        return null;
    }
}
