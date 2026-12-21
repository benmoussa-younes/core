// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Notifications;

public sealed record NotificationRequest(
    string Title,
    string Body,
    IReadOnlyList<NotificationAction>? Actions = null,
    uint ReplaceId = 0);
