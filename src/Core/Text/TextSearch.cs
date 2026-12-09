// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;
using System.Text.RegularExpressions;

namespace Core.Text;

public static class TextSearch
{
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    public static string? Validate(string query, SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(options);

        if (!options.UseRegex || query.Length == 0)
        {
            return null;
        }

        try
        {
            _ = BuildRegex(query, options);
            return null;
        }
        catch (ArgumentException exception)
        {
            return exception.Message;
        }
    }

    public static IReadOnlyList<TextMatch> FindAll(string text, string query, SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(options);

        if (query.Length == 0)
        {
            return [];
        }

        return options.UseRegex ? FindAllRegex(text, query, options) : FindAllLiteral(text, query, options);
    }

    public static TextMatch? FindFrom(string text, string query, SearchOptions options, int from)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(options);

        foreach (var match in FindAll(text, query, options))
        {
            if (match.Start >= from)
            {
                return match;
            }
        }

        return null;
    }

    public static TextReplacement ReplaceAll(string text, string query, string replacement, SearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(options);

        if (query.Length == 0)
        {
            return new TextReplacement(text, text.Length, 0);
        }

        if (options.UseRegex)
        {
            var result = BuildRegex(query, options).Replace(text, replacement);
            return new TextReplacement(result, result.Length, 0);
        }

        var matches = FindAllLiteral(text, query, options);
        if (matches.Count == 0)
        {
            return new TextReplacement(text, text.Length, 0);
        }

        var builder = new StringBuilder(text.Length);
        var position = 0;

        foreach (var match in matches)
        {
            builder.Append(text, position, match.Start - position);
            builder.Append(replacement);
            position = match.End;
        }

        builder.Append(text, position, text.Length - position);
        var replaced = builder.ToString();
        return new TextReplacement(replaced, replaced.Length, 0);
    }

    public static TextReplacement? ReplaceOne(
        string text,
        string query,
        string replacement,
        SearchOptions options,
        int from)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(options);

        if (query.Length == 0)
        {
            return null;
        }

        if (options.UseRegex)
        {
            var match = BuildRegex(query, options).Match(text, Math.Clamp(from, 0, text.Length));

            if (!match.Success)
            {
                return null;
            }

            var expanded = match.Result(replacement);
            var value = string.Concat(text.AsSpan(0, match.Index), expanded, text.AsSpan(match.Index + match.Length));
            return new TextReplacement(value, match.Index, expanded.Length);
        }

        var found = FindFrom(text, query, options, from);
        if (found is not { } literal)
        {
            return null;
        }

        var replaced = string.Concat(text.AsSpan(0, literal.Start), replacement, text.AsSpan(literal.End));
        return new TextReplacement(replaced, literal.Start, replacement.Length);
    }

    private static Regex BuildRegex(string pattern, SearchOptions options)
    {
        var effective = options.WholeWord ? string.Concat(@"\b(?:", pattern, @")\b") : pattern;
        var regexOptions = options.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase;
        return new Regex(effective, regexOptions, MatchTimeout);
    }

    private static List<TextMatch> FindAllRegex(string text, string query, SearchOptions options)
    {
        var matches = new List<TextMatch>();

        foreach (Match match in BuildRegex(query, options).Matches(text))
        {
            matches.Add(new TextMatch(match.Index, match.Length));
        }

        return matches;
    }

    private static List<TextMatch> FindAllLiteral(string text, string query, SearchOptions options)
    {
        var comparison = options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var matches = new List<TextMatch>();
        var index = 0;

        while (index <= text.Length - query.Length)
        {
            var found = text.IndexOf(query, index, comparison);
            if (found < 0)
            {
                break;
            }

            if (!options.WholeWord || IsWholeWord(text, found, query.Length))
            {
                matches.Add(new TextMatch(found, query.Length));
            }

            index = found + 1;
        }

        return matches;
    }

    private static bool IsWholeWord(string text, int start, int length)
    {
        var before = start == 0 || !IsWordCharacter(text[start - 1]);
        var after = start + length >= text.Length || !IsWordCharacter(text[start + length]);
        return before && after;
    }

    private static bool IsWordCharacter(char value) => char.IsLetterOrDigit(value) || value == '_';
}
