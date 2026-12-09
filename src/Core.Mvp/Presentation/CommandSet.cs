// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Presentation;

public sealed record CommandSet(IReadOnlyList<AppCommand> Commands)
{
    public static CommandSet Empty { get; } = new([]);
}
