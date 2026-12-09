// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal sealed class Slot
{
    private readonly Func<int, object?> _create;
    private readonly Action<object>? _destroy;
    private readonly object _grow = new();

    private object?[] _values;

    internal Slot(string name, int initialCount, Func<int, object?> create, Action<object>? destroy)
    {
        Name = name;
        _create = create;
        _destroy = destroy;
        _values = new object?[initialCount];
    }

    internal string Name { get; }

    internal object? Get(int workerIndex)
    {
        var values = Volatile.Read(ref _values);
        if (workerIndex < values.Length)
        {
            var warm = Volatile.Read(ref values[workerIndex]);
            if (warm is not null)
            {
                return warm;
            }
        }

        lock (_grow)
        {
            values = GrowToFitLocked(workerIndex + 1);

            var grown = _create(workerIndex);
            Volatile.Write(ref values[workerIndex], grown);
            return grown;
        }
    }

    internal void DisposeValues()
    {
        if (_destroy is null)
        {
            return;
        }

        var values = Volatile.Read(ref _values);

        for (var index = 0; index < values.Length; index++)
        {
            if (Volatile.Read(ref values[index]) is { } value)
            {
                _destroy(value);
            }
        }
    }

    internal object?[] GrowToFit(int length)
    {
        lock (_grow)
        {
            return GrowToFitLocked(length);
        }
    }

    private object?[] GrowToFitLocked(int length)
    {
        var values = Volatile.Read(ref _values);

        if (length <= values.Length)
        {
            return values;
        }

        var grown = new object?[length];
        Array.Copy(values, grown, values.Length);
        Volatile.Write(ref _values, grown);
        return grown;
    }
}
