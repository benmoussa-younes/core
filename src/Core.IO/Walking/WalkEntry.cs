// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.IO.Walking;

using Core.IO.Files;

public readonly struct WalkEntry
{
    public WalkEntry(string relativePath, string fullPath, WalkEntryKind kind, WalkSkipReason? skipReason)
        : this(relativePath, fullPath, kind, skipReason, FileIdentity.Unknown)
    {
    }

    public WalkEntry(
        string relativePath,
        string fullPath,
        WalkEntryKind kind,
        WalkSkipReason? skipReason,
        FileIdentity identity)
    {
        RelativePath = relativePath;
        FullPath = fullPath;
        Kind = kind;
        SkipReason = skipReason;
        Identity = identity;
    }

    public string RelativePath { get; }

    public string FullPath { get; }

    public WalkEntryKind Kind { get; }

    public WalkSkipReason? SkipReason { get; }

    public FileIdentity Identity { get; }

    public bool IsFile => Kind == WalkEntryKind.File;
}
