// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Presentation;

public sealed record ShellSnapshot(
    string Title,
    string Subtitle,
    CommandSet Commands,
    bool Busy = false,
    bool CanGoBack = false)
{
    public bool IsDirty { get; init; }

    public double? Progress { get; init; }
}
