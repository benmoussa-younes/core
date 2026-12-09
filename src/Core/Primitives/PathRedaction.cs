// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;

namespace Core.Primitives;

public static class PathRedaction
{
    public static string ForMessage(string? path) =>
        ForMessage(path, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static string ForMessage(string? path, string home)
    {
        ArgumentNullException.ThrowIfNull(home);

        if (string.IsNullOrEmpty(path))
        {
            return path ?? string.Empty;
        }

        var prefix = home.TrimEnd('/');

        if (prefix.Length == 0)
        {
            return path;
        }

        if (string.Equals(path, prefix, StringComparison.Ordinal))
        {
            return "~";
        }

        return path.Length > prefix.Length &&
            path.StartsWith(prefix, StringComparison.Ordinal) &&
            path[prefix.Length] == '/'
                ? string.Concat("~", path.AsSpan(prefix.Length))
                : path;
    }

    public static string Scrub(string? text) =>
        Scrub(text, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    public static string Scrub(string? text, string home)
    {
        ArgumentNullException.ThrowIfNull(home);

        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        var prefix = home.TrimEnd('/');

        if (prefix.Length == 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            var found = text.IndexOf(prefix, index, StringComparison.Ordinal);

            if (found < 0)
            {
                builder.Append(text, index, text.Length - index);
                break;
            }

            builder.Append(text, index, found - index);
            var end = found + prefix.Length;

            if (end == text.Length || !IsComponentCharacter(text[end]))
            {
                builder.Append('~');
                index = end;
                continue;
            }

            builder.Append(text, found, prefix.Length);
            index = end;
        }

        return builder.ToString();
    }

    private static bool IsComponentCharacter(char value) =>
        char.IsLetterOrDigit(value) || value is '_' or '-';
}
