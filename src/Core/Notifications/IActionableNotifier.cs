// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Notifications;

public interface IActionableNotifier : ISystemNotifier
{
    event Action<NotificationActionEvent>? ActionInvoked;

    ValueTask<Result<bool>> NotifyAsync(
        string title,
        string body,
        IReadOnlyList<NotificationAction> actions,
        CancellationToken cancellationToken = default);
}
