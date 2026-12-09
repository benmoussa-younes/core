// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux;

public readonly record struct UnixResourceLimit(ulong Soft, ulong Hard)
{
    public static UnixResourceLimit Unlimited => new(ulong.MaxValue, ulong.MaxValue);
}
