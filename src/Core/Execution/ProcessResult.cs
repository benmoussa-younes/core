// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Execution;

public sealed record ProcessResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool TimedOut = false,
    bool OutputTruncated = false)
{
    public override string ToString() =>
        $"ProcessResult {{ ExitCode = {ExitCode}, " +
        $"StandardOutputLength = {StandardOutput.Length}, " +
        $"StandardErrorLength = {StandardError.Length}, " +
        $"TimedOut = {TimedOut}, OutputTruncated = {OutputTruncated} }}";
}
