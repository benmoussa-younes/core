// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using Core.Primitives;
using Core.Results;


namespace Core.Platform.Linux;

public sealed class AtomicFileWriter : IAtomicFileWriter
{
    private readonly string _targetPath;
    private readonly string _directoryPath;
    private readonly string _temporaryPath;
    private readonly UnixFileMode _mode;
    private readonly FileStream _stream;
    private bool _finished;
    private bool _disposed;

    public AtomicFileWriter(string targetPath, UnixFileMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);

        _mode = mode;
        _targetPath = Path.GetFullPath(targetPath);
        _directoryPath = Path.GetDirectoryName(_targetPath) ?? ".";
        _temporaryPath = Path.Combine(
            _directoryPath,
            string.Concat(".", Path.GetFileName(_targetPath), "-", Guid.NewGuid().ToString("N"), ".tmp"));

        _stream = new FileStream(
            _temporaryPath,
            new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,

                UnixCreateMode = OperatingSystem.IsLinux() ? mode : throw new PlatformNotSupportedException(),
            });
    }

    public Stream Stream
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_finished)
            {
                throw new InvalidOperationException("The atomic writer is already finished; its stream is no longer valid.");
            }

            return _stream;
        }
    }

    public Result<bool> Commit()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_finished)
        {
            throw new InvalidOperationException("The atomic writer is already finished.");
        }

        try
        {
            if (!TryPrepareDestination(out var error))
            {
                return Result<bool>.Failure(error);
            }

            _stream.Flush(flushToDisk: true);
            _stream.Dispose();
            File.Move(_temporaryPath, _targetPath, overwrite: true);

            _ = LinuxFileSystem.TrySyncDirectory(_directoryPath);
            return Result<bool>.Success(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Result<bool>.Failure(
                new CoreError(
                    "io.commit_failed",
                    $"The artefact could not be committed: '{PathRedaction.ForMessage(_targetPath)}'."));
        }
        finally
        {
            _finished = true;
            _stream.Dispose();
            TryDelete(_temporaryPath);
        }
    }

    public void Abort()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        _stream.Dispose();
        TryDelete(_temporaryPath);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Abort();
    }

    private bool TryPrepareDestination([NotNullWhen(false)] out CoreError? error)
    {
        error = null;
        FileAttributes attributes;

        try
        {
            attributes = File.GetAttributes(_targetPath);
        }
        catch (FileNotFoundException)
        {
            return true;
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            error = new CoreError(
                "io.symbolic_link_target",
                $"The destination is a symbolic link; refusing to replace it: '{PathRedaction.ForMessage(_targetPath)}'.");
            return false;
        }

        if (OperatingSystem.IsLinux() &&
            (attributes & FileAttributes.Directory) == 0 &&
            LinuxFileSystem.TryStat(_targetPath, out var status) &&
            status.Type == LinuxFileType.RegularFile)
        {
            File.SetUnixFileMode(_temporaryPath, (UnixFileMode)status.Mode & _mode);
        }

        return true;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
