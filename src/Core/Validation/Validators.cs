// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Validation;

public static class Validators
{
    public static Result<string> NotBlank(string? value, string field)
    {
        ArgumentNullException.ThrowIfNull(field);

        return string.IsNullOrWhiteSpace(value)
            ? Result<string>.Failure(new CoreError(
                CoreErrorCodes.ValidationRequired,
                $"'{field}' is required."))
            : Result<string>.Success(value);
    }

    public static Result<string> MaxLength(string? value, int maximumLength, string field)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumLength, 1);
        ArgumentNullException.ThrowIfNull(field);

        if (string.IsNullOrWhiteSpace(value))
        {
            return Result<string>.Failure(new CoreError(
                CoreErrorCodes.ValidationRequired,
                $"'{field}' is required."));
        }

        return value.Length > maximumLength
            ? Result<string>.Failure(new CoreError(
                CoreErrorCodes.ValidationTooLong,
                $"'{field}' is longer than {maximumLength} characters."))
            : Result<string>.Success(value);
    }

    public static Result<int> Port(int value)
    {
        return value is >= 1 and <= 65_535
            ? Result<int>.Success(value)
            : Result<int>.Failure(new CoreError(
                CoreErrorCodes.ValidationPort,
                $"'{value}' is not a port between 1 and 65535."));
    }
}
