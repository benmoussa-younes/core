// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Presenters;
using Core.Mvp.Views;

namespace Core.Mvp.Composition;

public interface INavigationHost
{
    IView? Active { get; }

    void OpenTab(string id, string title, IView view);

    void OpenTab(string id, string title, IViewPresenter presenter) =>
        throw new NotSupportedException("This host does not bind presenter lifecycles.");

    void CloseTab(string id);

    ValueTask WhenIdleAsync() => ValueTask.CompletedTask;

    void Push(string title, string subtitle, IView view);

    void Push(string title, string subtitle, IViewPresenter presenter) =>
        throw new NotSupportedException("This host does not bind presenter lifecycles.");

    void Pop();
}
