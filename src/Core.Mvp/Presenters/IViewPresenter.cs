// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Views;

namespace Core.Mvp.Presenters;

public interface IViewPresenter : IPresenter
{
    IView View { get; }
}
