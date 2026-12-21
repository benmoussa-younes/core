// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform;

public interface IBackgroundService : IDisposable
{
    ValueTask<Result<bool>> IsTrayAvailableAsync(CancellationToken cancellationToken = default);

    ValueTask<Result<BackgroundCapabilities>> GetCapabilitiesAsync(CancellationToken cancellationToken = default);

    ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> ClearStatusAsync(CancellationToken cancellationToken = default);
}
