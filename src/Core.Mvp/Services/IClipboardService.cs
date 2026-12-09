// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IClipboardService : IService
{
    ValueTask SetTextAsync(string text, CancellationToken cancellationToken = default);

    ValueTask<string?> GetTextAsync(CancellationToken cancellationToken = default);

    ValueTask SetImageAsync(byte[] png, CancellationToken cancellationToken = default);

    ValueTask<byte[]?> GetImageAsync(CancellationToken cancellationToken = default);
}
