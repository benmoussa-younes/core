// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Presentation;
using Core.Notifications;
using Core.Platform;
using Core.Results;

namespace Core.Mvp.Services;

public interface IBackgroundController
{
    CloseBehavior CloseBehavior { get; set; }

    bool IsTrayAvailable { get; }

    Func<CancellationToken, ValueTask<bool>>? BackgroundCloseRequested { get; set; }

    event Action? BackgroundRequested;

    event Action<bool>? TrayAvailabilityChanged;

    event Action? TrayActivated;

    event Action<NotificationActionEvent>? NotificationActionInvoked;

    event Action<NotificationClosedEvent>? NotificationClosed;

    void ShowTray(string toolTip, CommandSet menu);

    void HideTray();

    void ShowWindow();

    ValueTask<Result<bool>> RefreshTrayAvailabilityAsync(CancellationToken cancellationToken = default);

    ValueTask<Result<BackgroundCapabilities>> GetCapabilitiesAsync(CancellationToken cancellationToken = default);

    ValueTask<Result<BackgroundRequestResult>> RequestBackgroundAsync(
        BackgroundRequest request,
        CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> SetStatusAsync(string message, CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> ClearStatusAsync(CancellationToken cancellationToken = default);

    ValueTask<Result<uint>> NotifyAsync(
        NotificationRequest request,
        CancellationToken cancellationToken = default);

    ValueTask<Result<bool>> CloseNotificationAsync(
        uint notificationId,
        CancellationToken cancellationToken = default);
}
