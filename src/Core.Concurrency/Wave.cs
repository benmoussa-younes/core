// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal abstract class Wave
{
    internal abstract void Run();

    internal sealed class Slice : Wave
    {
        private readonly long _start;
        private readonly long _end;
        private readonly long _step;
        private readonly bool _stepIsOne;
        private readonly Action<long> _body;
        private readonly FailureRecord _failures;
        private readonly Action<Exception>? _abortAction;

        internal Slice(
            long start,
            long end,
            long step,
            Action<long> body,
            FailureRecord failures,
            Action<Exception>? abortAction)
        {
            _start = start;
            _end = end;
            _step = step;
            _stepIsOne = step == 1;
            _body = body;
            _failures = failures;
            _abortAction = abortAction;
        }

        internal override void Run()
        {
            var index = _start;

            while (index < _end)
            {
                if (!_failures.ShouldKeepGoing)
                {
                    return;
                }

                if (!Body.RunOne(_body, index, _failures, _abortAction))
                {
                    return;
                }

                if (_stepIsOne)
                {
                    index++;
                    continue;
                }

                var next = (Int128)index + _step;
                if (next >= _end)
                {
                    return;
                }

                index = (long)next;
            }
        }
    }

    internal sealed class Claim : Wave
    {
        private readonly ClaimCursor _cursor;
        private readonly Action<long> _body;
        private readonly FailureRecord _failures;
        private readonly Action<Exception>? _abortAction;

        internal Claim(
            ClaimCursor cursor,
            Action<long> body,
            FailureRecord failures,
            Action<Exception>? abortAction)
        {
            _cursor = cursor;
            _body = body;
            _failures = failures;
            _abortAction = abortAction;
        }

        internal override void Run()
        {
            while (_failures.ShouldKeepGoing && _cursor.TryClaim(out var index))
            {
                if (!Body.RunOne(_body, index, _failures, _abortAction))
                {
                    return;
                }
            }
        }
    }

    internal sealed class ClaimChunk : Wave
    {
        private readonly ChunkCursor _cursor;
        private readonly int _chunkSize;
        private readonly Action<long> _body;
        private readonly FailureRecord _failures;
        private readonly Action<Exception>? _abortAction;

        internal ClaimChunk(
            ChunkCursor cursor,
            int chunkSize,
            Action<long> body,
            FailureRecord failures,
            Action<Exception>? abortAction)
        {
            _cursor = cursor;
            _chunkSize = chunkSize;
            _body = body;
            _failures = failures;
            _abortAction = abortAction;
        }

        internal override void Run()
        {
            while (_failures.ShouldKeepGoing && _cursor.TryClaim(_chunkSize, out var first, out var length))
            {
                for (var offset = 0; offset < length; offset++)
                {
                    if (!Body.RunOne(_body, _cursor.IndexAt(first + offset), _failures, _abortAction))
                    {
                        return;
                    }
                }
            }
        }
    }

    internal sealed class Tasks : Wave
    {
        private readonly Action[] _tasks;
        private readonly int _start;
        private readonly int _end;
        private readonly FailureRecord _failures;

        internal Tasks(Action[] tasks, int start, int end, FailureRecord failures)
        {
            _tasks = tasks;
            _start = start;
            _end = end;
            _failures = failures;
        }

        internal override void Run()
        {
            for (var index = _start; index < _end; index++)
            {
                try
                {
                    _tasks[index]();
                }
                catch (Exception exception)
                {
                    _failures.Record(index, exception);
                }
            }
        }
    }
}
