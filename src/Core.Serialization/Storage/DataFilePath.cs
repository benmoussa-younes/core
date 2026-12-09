// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Primitives;

namespace Core.Serialization.Storage;

internal static class DataFilePath
{
    internal static string Combine(string directory, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var validated = PathComponent.Validate(name);
        if (validated.TryGetError(out var error))
        {
            throw new ArgumentException(error.Message, nameof(name));
        }

        return Path.Combine(directory, validated.Value);
    }
}
