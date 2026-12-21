// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Results;

namespace Core.Notifications;

public interface IActionableNotifier : ISystemNotifier, INotifierStatus
{
    event Action<NotificationActionEvent>? ActionInvoked;

    event Action<NotificationClosedEvent>? NotificationClosed;

    ValueTask<Result<uint>> NotifyAsync(
        string title,
        string body,
        IReadOnlyList<NotificationAction> actions,
        CancellationToken cancellationToken = default);

    ValueTask<Result<uint>> NotifyAsync(
        NotificationRequest request,
        CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> CloseNotificationAsync(
        uint notificationId,
        CancellationToken cancellationToken = default);
}
