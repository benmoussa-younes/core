// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;
namespace Core.Mvp.Views;

public interface IView
{
    void SetBusy(bool busy);

    void ShowError(CoreError error);
}
