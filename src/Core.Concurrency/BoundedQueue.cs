// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later


namespace Core.Concurrency;

public sealed class BoundedQueue<T> : IDisposable
{
    private readonly Queue<T> _items;
    private readonly object _gate = new();
    private readonly int _capacity;

    private bool _closed;
    private bool _disposed;

    public BoundedQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        if (capacity > MaximumCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                $"The capacity must be between 1 and {MaximumCapacity}.");
        }

        _capacity = capacity;
        _items = new Queue<T>(capacity);
    }

    public const int MaximumCapacity = 0X7FEFFFFF;

    public int Capacity => _capacity;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    public bool IsClosed
    {
        get
        {
            lock (_gate)
            {
                return _closed;
            }
        }
    }

    public bool Push(T item)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            while (_items.Count == _capacity && !_closed)
            {
                Monitor.Wait(_gate);
            }

            if (_closed)
            {
                return false;
            }

            _items.Enqueue(item);
            Monitor.PulseAll(_gate);
            return true;
        }
    }

    public bool Pop(out T item)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            while (_items.Count == 0 && !_closed)
            {
                Monitor.Wait(_gate);
            }

            if (_items.Count == 0)
            {
                item = default!;
                return false;
            }

            item = _items.Dequeue();
            Monitor.PulseAll(_gate);
            return true;
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            Monitor.PulseAll(_gate);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _closed = true;
            _items.Clear();
            Monitor.PulseAll(_gate);
        }
    }
}
