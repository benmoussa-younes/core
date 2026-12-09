// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Notifications;

public interface ISystemNotifier
{
    ValueTask NotifyAsync(string title, string body, CancellationToken cancellationToken = default);
}
