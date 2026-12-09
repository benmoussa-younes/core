// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;
using Core.UI.Hosting;

namespace Core.UI.Dialogs;

internal sealed class PromptService : IPromptService
{
    private readonly PromptDialog _dialog;
    private readonly DialogGate _gate;

    public PromptService(PromptDialog dialog, DialogGate? gate = null)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        _dialog = dialog;
        _gate = gate ?? new DialogGate();
    }

    public ValueTask<string?> PromptAsync(PromptRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        UiServices.Dispatcher.VerifyAccess();

        return PromptAsyncCore(request, cancellationToken);
    }

    private ValueTask<string?> PromptAsyncCore(PromptRequest request, CancellationToken cancellationToken) =>
        DialogSession.RunAsync(
            _gate,
            () => _dialog.ShowAsync(request),
            task => _dialog.Dismiss(task),
            null,
            cancellationToken);
}
