// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Diagnostics;

public sealed class NullApplicationLogger : IApplicationLogger
{
    private NullApplicationLogger()
    {
    }

    public static NullApplicationLogger Instance { get; } = new();

    public void Log(LogLevel level, string message)
    {
    }

    public void Dispose()
    {
    }
}
