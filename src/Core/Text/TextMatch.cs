// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Text;

public readonly record struct TextMatch(int Start, int Length)
{
    public int End => Start + Length;
}
