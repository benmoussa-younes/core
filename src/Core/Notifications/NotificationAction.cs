// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Notifications;

public sealed record NotificationAction(string Id, string Label)
{
    public const string DefaultId = "default";
}
