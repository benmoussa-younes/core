// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text.Encodings.Web;

namespace Core.Serialization.Codecs.Json;

public static class JsonEscaping
{
    public static JavaScriptEncoder Default => JavaScriptEncoder.Default;

    public static JavaScriptEncoder Utf8Raw { get; } = new Utf8RawEncoder();

    private sealed class Utf8RawEncoder : JavaScriptEncoder
    {
        private const string HexDigits = "0123456789abcdef";

        public override int MaxOutputCharactersPerInputCharacter => 6;

        public override bool WillEncode(int unicodeScalar) =>
            unicodeScalar is '"' or '\\'
            || unicodeScalar < 0x20
            || unicodeScalar == 0x7F
            || unicodeScalar == 0x2028
            || unicodeScalar == 0x2029
            || unicodeScalar is >= 0xD800 and <= 0xDFFF;

        public override unsafe int FindFirstCharacterToEncode(char* text, int textLength)
        {
            for (var index = 0; index < textLength; index++)
            {
                var current = text[index];

                if (current is '"' or '\\'
                    || current < 0x20
                    || current == 0x7F
                    || current == '\u2028'
                    || current == '\u2029'
                    || char.IsSurrogate(current))
                {
                    return index;
                }
            }

            return -1;
        }

        public override unsafe bool TryEncodeUnicodeScalar(int unicodeScalar, char* buffer, int bufferLength, out int written)
        {
            written = 0;

            if (unicodeScalar is '"' or '\\')
            {
                if (bufferLength < 2)
                {
                    return false;
                }

                buffer[0] = '\\';
                buffer[1] = (char)unicodeScalar;
                written = 2;
                return true;
            }

            if (unicodeScalar is < 0x20 or 0x7F or 0x2028 or 0x2029)
            {
                if (bufferLength < 6)
                {
                    return false;
                }

                buffer[0] = '\\';
                buffer[1] = 'u';
                buffer[2] = HexDigits[(unicodeScalar >> 12) & 0xF];
                buffer[3] = HexDigits[(unicodeScalar >> 8) & 0xF];
                buffer[4] = HexDigits[(unicodeScalar >> 4) & 0xF];
                buffer[5] = HexDigits[unicodeScalar & 0xF];
                written = 6;
                return true;
            }

            return false;
        }
    }
}
