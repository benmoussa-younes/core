// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Text;

public static class LineEndingDetector
{
    public static LineEnding Detect(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var carriageReturnLineFeed = 0;
        var lineFeed = 0;
        var carriageReturn = 0;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (character == '\r')
            {
                if (index + 1 < text.Length && text[index + 1] == '\n')
                {
                    carriageReturnLineFeed++;
                    index++;
                }
                else
                {
                    carriageReturn++;
                }
            }
            else if (character == '\n')
            {
                lineFeed++;
            }
        }

        if (carriageReturnLineFeed > lineFeed && carriageReturnLineFeed >= carriageReturn)
        {
            return LineEnding.CarriageReturnLineFeed;
        }

        return carriageReturn > lineFeed && carriageReturn > carriageReturnLineFeed
            ? LineEnding.CarriageReturn
            : LineEnding.LineFeed;
    }
}
