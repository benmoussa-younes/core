// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.UI.Hosting;

namespace Core.UI.Dialogs;

internal static class DialogSession
{
    internal static async ValueTask<T> RunAsync<T>(
        DialogGate gate,
        Func<Task<T>> show,
        Action<Task<T>> dismiss,
        T cancelledResult,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return cancelledResult;
        }

        DialogGate.Lease lease;

        try
        {
            lease = await gate.EnterAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return cancelledResult;
        }

        using (lease)
        {
            var task = show();
            var cancelled = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task? dismissal = null;

            using var registration = cancellationToken.Register(() =>
            {
                var dismissed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                dismissal = dismissed.Task;

                void Close()
                {
                    dismiss(task);
                    dismissed.TrySetResult();
                }

                if (UiServices.Dispatcher.CheckAccess())
                {
                    Close();
                }
                else if (UiServices.Dispatcher.IsAvailable)
                {
                    UiServices.Dispatcher.Post(Close);
                }
                else
                {
                    dismissed.TrySetResult();
                }

                cancelled.TrySetResult(cancelledResult);
            });

            var completed = await Task.WhenAny(task, cancelled.Task).ConfigureAwait(true);
            var result = completed == task ? await task.ConfigureAwait(true) : cancelledResult;

            if (completed != task && dismissal is not null)
            {
                await dismissal.ConfigureAwait(true);
            }

            return result;
        }
    }
}
