// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Serialization.Codecs.Json;

public readonly struct JsonNumberFormat
{
    private readonly Func<double, string>? _renderer;

    private JsonNumberFormat(Func<double, string>? renderer) => _renderer = renderer;

    public static JsonNumberFormat Default => default;

    public bool HasCustomRenderer => _renderer is not null;

    public static JsonNumberFormat From(Func<double, string> renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);

        return new JsonNumberFormat(renderer);
    }

    internal string? Render(double value) => _renderer?.Invoke(value);
}
