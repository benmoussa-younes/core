// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;

namespace Core.Results;

public readonly struct Result<T>
{
    private readonly T? _value;
    private readonly CoreError? _error;

    private Result(T? value, CoreError? error)
    {
        _value = value;
        _error = error;
    }

    public bool IsSuccess => _error is null;

    public bool IsFailure => _error is not null;

    public T Value => _error is null
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    public CoreError Error => _error
        ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result<T> Success(T value)
    {
        return new Result<T>(value, null);
    }

    public static Result<T> Failure(CoreError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default, error);
    }

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (_error is null)
        {
            value = _value!;
            return true;
        }

        value = default;
        return false;
    }

    public bool TryGetError([NotNullWhen(true)] out CoreError? error)
    {
        if (_error is not null)
        {
            error = _error;
            return true;
        }

        error = null;
        return false;
    }

    public Result<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return _error is null
            ? Result<TResult>.Success(map(_value!))
            : Result<TResult>.Failure(_error);
    }

    public Result<TResult> Bind<TResult>(Func<T, Result<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return _error is null
            ? bind(_value!)
            : Result<TResult>.Failure(_error);
    }

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<CoreError, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return _error is null ? onSuccess(_value!) : onFailure(_error);
    }

    public T ValueOr(T fallback)
    {
        return _error is null ? _value! : fallback;
    }

    public T ValueOr(Func<CoreError, T> fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);

        return _error is null ? _value! : fallback(_error);
    }
}
