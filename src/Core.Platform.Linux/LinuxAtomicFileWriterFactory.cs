// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Primitives;
using Core.Results;

namespace Core.Platform.Linux;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
public sealed class LinuxAtomicFileWriterFactory : IAtomicFileWriterFactory
{
    private const UnixFileMode OwnerOnlyFile =
        UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode DefaultFile =
        UnixFileMode.UserRead | UnixFileMode.UserWrite |
        UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    public Result<IAtomicFileWriter> Create(string targetPath, AtomicFileOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);
        ArgumentNullException.ThrowIfNull(options);

        try
        {
            var mode = options.OwnerOnly ? OwnerOnlyFile : DefaultFile;
            return Result<IAtomicFileWriter>.Success(new AtomicFileWriter(targetPath, mode));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Result<IAtomicFileWriter>.Failure(new CoreError(
                "io.commit_failed",
                $"The artefact writer could not be created: '{PathRedaction.ForMessage(targetPath)}'."));
        }
    }

    public void EnsureDirectory(string path, bool ownerOnly)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var created = !Directory.Exists(path);
        Directory.CreateDirectory(path);

        if (!ownerOnly || !OperatingSystem.IsLinux())
        {
            return;
        }

        if (created)
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return;
        }

        if (LinuxFileSystem.TryStat(path, out var status) &&
            status.Type == LinuxFileType.Directory &&
            (status.Mode & 0x12) != 0)
        {
            throw new IOException("The directory is group- or world-writable.");
        }
    }
}
