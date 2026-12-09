// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface IPromptService
{
    ValueTask<string?> PromptAsync(PromptRequest request, CancellationToken cancellationToken = default);
}
