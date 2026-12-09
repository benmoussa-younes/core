// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Execution;

public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? StandardInput = null,
    IReadOnlyDictionary<string, string>? Environment = null,
    TimeSpan? Timeout = null,
    int MaxOutputBytes = 1_048_576)
{
    public override string ToString() =>
        $"ProcessRequest {{ FileName = {FileName}, ArgumentCount = {Arguments.Count}, " +
        $"StandardInput = {(StandardInput is null ? "null" : "[redacted]")}, " +
        $"EnvironmentCount = {Environment?.Count ?? 0}, Timeout = {Timeout}, " +
        $"MaxOutputBytes = {MaxOutputBytes} }}";
}
