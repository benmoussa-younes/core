// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform;

public interface ISystemLinkLauncher
{
    ValueTask<Result<bool>> OpenAsync(string url, CancellationToken cancellationToken = default);
}
