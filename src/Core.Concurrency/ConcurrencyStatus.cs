// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public enum ConcurrencyStatus
{
    Completed = 0,

    Aborted = 1,

    Faulted = 2,
}
