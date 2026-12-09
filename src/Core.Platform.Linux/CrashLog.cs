// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using System.Runtime.Versioning;
using Core.Diagnostics;
using Core.Primitives;
using Core.Security;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class CrashLog : ICrashLog
{
    private readonly RotatingTextFile _file;
    private readonly TimeProvider _timeProvider;
    private readonly Func<string, string> _redact;
    private readonly int _maximumLines;
    private int _disposed;

    public CrashLog(
        string path,
        long maxBytes = 1_048_576,
        int retainedFiles = 5,
        int maximumLines = 200,
        TimeProvider? timeProvider = null,
        Func<string, string>? redact = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumLines, 1);

        _file = new RotatingTextFile(path, maxBytes) { RetainedFiles = retainedFiles };
        _timeProvider = timeProvider ?? TimeProvider.System;
        _redact = redact ?? (static line => PathRedaction.Scrub(line));
        _maximumLines = maximumLines;
    }

    public string Path => _file.Path;

    public void Write(Exception exception, string? context = null)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var timestamp = _timeProvider
            .GetUtcNow()
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        try
        {
            _file.WriteLine(context is null
                ? string.Concat(timestamp, " [crash]")
                : string.Concat(timestamp, " [crash] ", LogRedaction.SingleLine(_redact(SecretRedaction.Scrub(context)), 256)));

            var lines = exception.ToString().Split('\n');
            var written = 0;

            foreach (var line in lines)
            {
                if (written == _maximumLines)
                {
                    break;
                }

                _file.WriteLine(LogRedaction.SingleLine(_redact(SecretRedaction.Scrub(line.TrimEnd('\r'))), 2_048));
                written++;
            }
        }
        catch (Exception failure) when (
            failure is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _file.Dispose();
    }
}
