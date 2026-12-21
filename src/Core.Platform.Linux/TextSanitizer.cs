// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;

namespace Core.Platform.Linux;

internal static class TextSanitizer
{
    internal static string Sanitize(string? value, int maximumLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumLength, 1);

        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(value.Length, maximumLength));
        var pendingSpace = false;

        foreach (var character in value)
        {
            if (IsUnsafe(character) || char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace && builder.Length < maximumLength)
            {
                builder.Append(' ');
            }

            pendingSpace = false;

            if (builder.Length >= maximumLength)
            {
                break;
            }

            if (char.IsHighSurrogate(character) && builder.Length == maximumLength - 1)
            {
                break;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static bool IsUnsafe(char character) =>
        char.IsControl(character)
        || character is '\u2028' or '\u2029'
        || character is >= '\u202A' and <= '\u202E'
        || character is >= '\u2066' and <= '\u2069';
}
