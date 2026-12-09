// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.Chrome;

public sealed class TabCloseRequestedEventArgs : EventArgs
{
    public TabCloseRequestedEventArgs(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        Id = id;
    }

    public string Id { get; }

    public bool Cancel { get; set; }
}
