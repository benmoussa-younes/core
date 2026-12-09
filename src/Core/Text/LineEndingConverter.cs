// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Text;

public static class LineEndingConverter
{
    public static string ToLineFeed(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Contains('\r')
            ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n')
            : text;
    }

    public static string FromLineFeed(string text, LineEnding lineEnding)
    {
        ArgumentNullException.ThrowIfNull(text);

        return lineEnding switch
        {
            LineEnding.CarriageReturnLineFeed => text.Replace("\n", "\r\n", StringComparison.Ordinal),
            LineEnding.CarriageReturn => text.Replace('\n', '\r'),
            _ => text,
        };
    }
}
