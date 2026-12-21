// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

internal enum DBusReplyKind
{
    None,
    Boolean,
    Unsigned,
    Path,
    VariantUnsigned,
    RequestResponse,
    ActionInvoked,
    NotificationClosed,
}
