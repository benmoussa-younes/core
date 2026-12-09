// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;
namespace Core.Capabilities;

public interface ICapability<in TRequest, TResponse>
{
    ValueTask<Result<TResponse>> InvokeAsync(
        TRequest request,
        CancellationToken cancellationToken = default);
}
