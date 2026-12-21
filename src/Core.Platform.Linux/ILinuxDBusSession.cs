// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Platform.Linux;

internal interface ILinuxDBusSession : IDisposable
{
    ValueTask<Result<string>> GetUniqueNameAsync(TimeSpan timeout, CancellationToken cancellationToken);

    ValueTask<Result<DBusValue>> CallAsync(
        DBusMethodCall call,
        TimeSpan timeout,
        CancellationToken cancellationToken);

    ValueTask<Result<IDisposable>> SubscribeAsync(
        DBusMatchRule rule,
        Action<DBusValue> handler,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}
