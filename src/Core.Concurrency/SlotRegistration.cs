// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Concurrency;

public sealed class SlotRegistration
{
    internal SlotRegistration(Slot slot)
    {
        Slot = slot;
    }

    public string Name => Slot.Name;

    internal Slot Slot { get; }
}
