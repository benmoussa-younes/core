// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

internal static class Body
{
    internal static bool RunOne(
        Action<long> body,
        long index,
        FailureRecord failures,
        Action<Exception>? abortAction)
    {
        try
        {
            body(index);
            return true;
        }
        catch (Exception exception)
        {
            failures.Record(index, exception);

            if (abortAction is { } abort)
            {
                InvokeAbort(abort, exception);
            }

            return failures.CollectAll;
        }
    }

    internal static void InvokeAbort(Action<Exception> abort, Exception exception)
    {
        try
        {
            abort(exception);
        }
        catch (Exception)
        {
        }
    }
}
