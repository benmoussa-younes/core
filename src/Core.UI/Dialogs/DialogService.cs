// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;
using Core.UI.Hosting;

namespace Core.UI.Dialogs;

internal sealed class DialogService : IDialogService
{
    private readonly ConfirmDialog _dialog;
    private readonly DialogGate _gate;

    public DialogService(ConfirmDialog dialog, DialogGate? gate = null)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        _dialog = dialog;
        _gate = gate ?? new DialogGate();
    }

    public ValueTask<ConfirmResult> ConfirmAsync(ConfirmRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        UiServices.Dispatcher.VerifyAccess();

        return ConfirmAsyncCore(request, cancellationToken);
    }

    public async ValueTask<SavePromptChoice> ConfirmSaveAsync(string documentName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(documentName);

        var answer = await ConfirmAsync(
            new ConfirmRequest(
                $"Save changes to {documentName}?",
                "Your changes are lost otherwise.",
                "Save",
                "Discard",
                "Cancel"),
            cancellationToken).ConfigureAwait(false);

        return answer switch
        {
            ConfirmResult.Accept => SavePromptChoice.Save,
            ConfirmResult.Alternative => SavePromptChoice.Discard,
            _ => SavePromptChoice.Cancel,
        };
    }

    public async ValueTask<QuitChoice> ConfirmQuitAsync(CancellationToken cancellationToken = default)
    {
        var answer = await ConfirmAsync(
            new ConfirmRequest("Quit?", string.Empty, "Quit"),
            cancellationToken).ConfigureAwait(false);

        return answer == ConfirmResult.Accept ? QuitChoice.Quit : QuitChoice.Cancel;
    }

    private ValueTask<ConfirmResult> ConfirmAsyncCore(ConfirmRequest request, CancellationToken cancellationToken) =>
        DialogSession.RunAsync(
            _gate,
            () => _dialog.ShowAsync(request),
            task => _dialog.Dismiss(task),
            ConfirmResult.Cancel,
            cancellationToken);
}
