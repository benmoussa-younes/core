// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.IO.Walking;

public static class WalkSkipReasonNames
{
    public static string ToName(WalkSkipReason reason)
    {
        return reason switch
        {
            WalkSkipReason.SymbolicLink => "symlink",
            WalkSkipReason.Cycle => "cycle",
            WalkSkipReason.NonUtf8 => "non-utf8",
            WalkSkipReason.Unreadable => "unreadable",
            WalkSkipReason.PseudoFilesystem => "pseudo_filesystem",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown walk skip reason."),
        };
    }
}
