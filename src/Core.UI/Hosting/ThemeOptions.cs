// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;

namespace Core.UI.Hosting;

public sealed record ThemeOptions
{
    public FontFamily? UiFont { get; init; }

    public FontFamily? MonospaceFont { get; init; }

    public double? BaseFontSize { get; init; }
}
