// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Text;

public sealed record TextDocument(string Text, LineEnding LineEnding, bool HasBom)
{
    public static TextDocument Empty { get; } = new(string.Empty, LineEnding.LineFeed, false);
}
