// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Presentation;
using Core.Mvp.Services;

namespace Core.Mvp.Composition;

public interface IApplicationHost : IViewHost
{
    INavigationHost Navigation { get; }

    ITrayService Tray { get; }

    CloseBehavior CloseBehavior { get; set; }

    void SetApplicationMenu(CommandSet menu);

    event Action? Activated;

    void ShowWindow();

    void HideWindow();

    void Quit() => _ = QuitAsync().AsTask();

    ValueTask QuitAsync() => ValueTask.CompletedTask;

    ValueTask ShutdownAsync() => ValueTask.CompletedTask;
}
