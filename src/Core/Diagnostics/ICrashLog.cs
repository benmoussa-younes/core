// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Diagnostics;

public interface ICrashLog : IDisposable
{
    string Path { get; }

    void Write(Exception exception, string? context = null);
}
