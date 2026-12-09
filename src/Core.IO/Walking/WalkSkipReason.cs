// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.IO.Walking;

public enum WalkSkipReason
{
    SymbolicLink,

    Cycle,

    NonUtf8,

    Unreadable,

    PseudoFilesystem,
}
