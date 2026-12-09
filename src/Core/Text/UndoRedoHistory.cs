// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Text;

public sealed class UndoRedoHistory<T>
    where T : class
{
    private readonly int _capacity;
    private readonly List<T> _undo = [];
    private readonly List<T> _redo = [];

    public UndoRedoHistory(int capacity = 200)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int UndoCount => _undo.Count;

    public int RedoCount => _redo.Count;

    public void Record(T before, bool coalesce = false)
    {
        ArgumentNullException.ThrowIfNull(before);

        if (!coalesce)
        {
            _undo.Add(before);

            if (_undo.Count > _capacity)
            {
                _undo.RemoveAt(0);
            }
        }

        _redo.Clear();
    }

    public T? Undo(T current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_undo.Count == 0)
        {
            return null;
        }

        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(current);
        return previous;
    }

    public T? Redo(T current)
    {
        ArgumentNullException.ThrowIfNull(current);

        if (_redo.Count == 0)
        {
            return null;
        }

        var next = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(current);
        return next;
    }

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }
}
