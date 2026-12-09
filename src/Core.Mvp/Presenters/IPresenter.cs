// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Presenters;

public interface IPresenter : IAsyncDisposable
{
    bool IsBusy { get; }

    ValueTask InitializeAsync(CancellationToken cancellationToken = default);

    ValueTask ActivateAsync(CancellationToken cancellationToken = default);

    ValueTask DeactivateAsync(CancellationToken cancellationToken = default);
}
