// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Primitives;

namespace Core.Paths;

public static class SingleInstanceSocketName
{
    public static string For(string vendor, string application)
    {
        return string.Concat(
            Component(vendor, nameof(vendor)),
            "-",
            Component(application, nameof(application)),
            ".socket");
    }

    public static string For(string vendor, string application, string user)
    {
        return string.Concat(
            Component(vendor, nameof(vendor)),
            "-",
            Component(application, nameof(application)),
            "-",
            Component(user, nameof(user)),
            ".sock");
    }

    private static string Component(string value, string parameterName)
    {
        var validated = PathComponent.Validate(value);

        if (validated.TryGetError(out var error))
        {
            throw new ArgumentException(error.Message, parameterName);
        }

        return validated.Value;
    }
}
