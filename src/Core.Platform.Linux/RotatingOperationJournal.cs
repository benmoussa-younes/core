// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using System.Runtime.Versioning;
using Core.Diagnostics;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class RotatingOperationJournal : IOperationJournal, IDisposable
{
    private readonly RotatingTextFile _file;
    private readonly TimeProvider _timeProvider;
    private int _disposed;

    public RotatingOperationJournal(
        string path,
        long maxBytes = 1_048_576,
        int retainedFiles = 5,
        TimeProvider? timeProvider = null)
    {
        _file = new RotatingTextFile(path, maxBytes) { RetainedFiles = retainedFiles };
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Path => _file.Path;

    public void Record(string operation, string message)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(message);

        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        var timestamp = _timeProvider
            .GetUtcNow()
            .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var line = string.Concat(
            timestamp,
            " [",
            LogRedaction.SingleLine(operation, 128),
            "] ",
            LogRedaction.SingleLine(message));

        try
        {
            _file.WriteLine(line);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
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
