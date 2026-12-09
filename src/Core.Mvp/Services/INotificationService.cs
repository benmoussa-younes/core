// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public interface INotificationService
{
    NotificationOptions Options { get; set; }

    void Toast(string message, MessageSeverity severity = MessageSeverity.Information);

    void Banner(string message, MessageSeverity severity = MessageSeverity.Error);

    void DismissBanner();
}
