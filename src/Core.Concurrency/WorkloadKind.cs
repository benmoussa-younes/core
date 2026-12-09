// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public enum WorkloadKind
{
    Unknown = 0,

    CpuBound = 1,

    IoBound = 2,
}
