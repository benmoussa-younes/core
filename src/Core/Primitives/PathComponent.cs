// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text;
using Core.Results;

namespace Core.Primitives;

public static class PathComponent
{
    public const int MaxBytes = 255;

    public static Result<string> Validate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value is "." or ".." ||
            value.Contains('/') ||
            value.Contains('\\') ||
            value != value.Trim() ||
            HasControlCharacter(value) ||
            Encoding.UTF8.GetByteCount(value) > MaxBytes)
        {
            return Result<string>.Failure(new CoreError(
                CoreErrorCodes.PathsInvalidComponent,
                $"'{Display(value)}' is not a valid path component."));
        }

        return Result<string>.Success(value);
    }

    public static bool IsValid(string? value) => Validate(value).IsSuccess;

    private static bool HasControlCharacter(string value)
    {
        foreach (var character in value)
        {
            if (char.IsControl(character))
            {
                return true;
            }
        }

        return false;
    }

    private static string Display(string? value)
    {
        if (value is null)
        {
            return "null";
        }

        var builder = new StringBuilder(Math.Min(value.Length, 64));

        foreach (var character in value)
        {
            if (builder.Length == 64)
            {
                builder.Append('…');
                break;
            }

            builder.Append(char.IsControl(character) ? '?' : character);
        }

        return builder.ToString();
    }
}
