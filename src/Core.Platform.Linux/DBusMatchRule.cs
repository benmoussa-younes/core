// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

internal sealed record DBusMatchRule(
    string? Sender,
    string? Path,
    string Interface,
    string Member,
    DBusReplyKind ReplyKind = DBusReplyKind.None);
