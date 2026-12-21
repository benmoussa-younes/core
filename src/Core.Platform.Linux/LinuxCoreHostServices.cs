// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using Core.Diagnostics;
using Core.Execution;
using Core.Notifications;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class LinuxCoreHostServices : ICoreHostServices, IBackgroundHostServices, IDisposable
{
    private readonly SystemProcessRunner _processes = new();
    private readonly SystemLinkLauncher _links;
    private readonly LinuxBackgroundService _background;

    public LinuxCoreHostServices()
    {
        _links = new SystemLinkLauncher(_processes);
        _background = new LinuxBackgroundService();
    }

    public IProcessRunner Processes => _processes;

    public ISystemLinkLauncher Links => _links;

    public IBackgroundService Background => _background;

    public IApplicationLogger CreateLogger(string path, long maxBytes, int retainedFiles) =>
        new RotatingFileLogger(path, maxBytes, retainedFiles);

    public IOperationJournal CreateJournal(string path, long maxBytes, int retainedFiles) =>
        new RotatingOperationJournal(path, maxBytes, retainedFiles);

    public ICrashLog CreateCrashLog(string path, long maxBytes, int retainedFiles, int maximumLines) =>
        new CrashLog(path, maxBytes, retainedFiles, maximumLines);

    public ISingleInstance CreateSingleInstance(string socketPath) => new SingleInstanceLock(socketPath);

    public ISystemNotifier CreateNotifier(string application) => new NotifySendNotifier(_processes, application);

    public void Dispose() => _background.Dispose();

    public void PrepareStateDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!Directory.Exists(path))
        {
            if (File.Exists(path) || new FileInfo(path).LinkTarget is not null)
            {
                throw new IOException("The state path is not a directory.");
            }

            CreateOwnerOnly(path);
            return;
        }

        if (new FileInfo(path).LinkTarget is not null)
        {
            throw new IOException("The state directory is a symbolic link.");
        }

        if (LinuxFileSystem.TryStat(path, out var status) &&
            status.Type == LinuxFileType.Directory &&
            (status.Mode & 0x12) != 0)
        {
            throw new IOException("The state directory is group- or world-writable.");
        }
    }

    private static void CreateOwnerOnly(string path)
    {
        var missing = new Stack<string>();
        var current = path;

        while (!string.IsNullOrEmpty(current) && !Directory.Exists(current))
        {
            missing.Push(current);
            current = Path.GetDirectoryName(current);
        }

        while (missing.Count > 0)
        {
            var directory = missing.Pop();
            Directory.CreateDirectory(directory);

            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(
                    directory,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
    }
}
