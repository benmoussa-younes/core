// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text.RegularExpressions;

namespace Core.Security;

public static class SecretRedaction
{
    private static readonly Regex KeyValue = new(
        @"\b(password|passwd|pwd|token|secret|authorization|api[_-]?key|access[_-]?key|private[_-]?key)\b\s*[:=]\s*[^\r\n,;]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex UriUserInfo = new(
        @"\b([a-z][a-z0-9+.-]*://)[^/\s@]+@",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    public static string Scrub(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        try
        {
            var withoutKeyValues = KeyValue.Replace(value, "$1=[redacted]");
            return UriUserInfo.Replace(withoutKeyValues, "$1[redacted]@");
        }
        catch (RegexMatchTimeoutException)
        {
            return "[redacted]";
        }
    }
}
