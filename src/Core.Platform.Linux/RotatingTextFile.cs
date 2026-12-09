// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class RotatingTextFile : IDisposable
{
    private const UnixFileMode OwnerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly string _path;
    private readonly long _maxBytes;
    private int _retainedFiles = 1;
    private readonly object _gate = new();
    private StreamWriter? _writer;
    private bool _disposed;

    public RotatingTextFile(string path, long maxBytes = 1_048_576)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);

        _path = path;
        _maxBytes = maxBytes;
    }

    public string Path => _path;

    public int RetainedFiles
    {
        get => _retainedFiles;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _retainedFiles = value;
        }
    }

    public void WriteLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gate)
        {
            EnsureWriter();
            _writer!.WriteLine(line);
            _writer.Flush();

            if (_writer.BaseStream.Position >= _maxBytes)
            {
                Rotate();
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void EnsureWriter()
    {
        if (_writer is not null)
        {
            return;
        }

        if (System.IO.Path.GetDirectoryName(_path) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);

            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        if (!LinuxFileSystem.TryOpenAppendNoFollow(_path, OwnerOnly, out var handle) || handle is null)
        {
            throw new IOException($"The log path '{_path}' could not be opened for append.");
        }

        _writer = new StreamWriter(new FileStream(handle, FileAccess.Write));

        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(_path, OwnerOnly);
        }
    }

    private void Rotate()
    {
        _writer!.Dispose();
        _writer = null;

        var oldest = string.Concat(_path, ".", _retainedFiles.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (File.Exists(oldest))
        {
            File.Delete(oldest);
        }

        for (var index = _retainedFiles - 1; index >= 1; index--)
        {
            var source = string.Concat(_path, ".", index.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (File.Exists(source))
            {
                File.Move(source, string.Concat(_path, ".", (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)), overwrite: true);
            }
        }

        File.Move(_path, string.Concat(_path, ".1"), overwrite: true);
    }
}
