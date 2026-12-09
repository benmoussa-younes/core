// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Views;
using Core.Mvp.Presentation;
using Core.Mvp.Presenters;
using Core.Mvp.Services;

namespace Core.Mvp.Composition;

public interface IViewHost
{
    IDialogService Dialogs { get; }

    IPromptService Prompts => throw new NotSupportedException("This host does not provide prompts.");

    INotificationService Notifications { get; }

    IFilePicker Files { get; }

    IFolderPicker Folders => throw new NotSupportedException("This host does not provide a folder picker.");

    IClipboardService Clipboard { get; }

    event Action<IView, string> CommandInvoked;

    void SetSnapshot(ShellSnapshot snapshot);

    void SetSnapshot(IViewPresenter presenter, ShellSnapshot snapshot) =>
        throw new NotSupportedException("This host cannot publish a snapshot for a specific presenter.");
}
