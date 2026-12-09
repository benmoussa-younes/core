// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Diagnostics;
using Core.Execution;
using Core.Notifications;

namespace Core.Platform;

public interface ICoreHostServices
{
    IProcessRunner Processes { get; }

    ISystemLinkLauncher Links { get; }

    IApplicationLogger CreateLogger(string path, long maxBytes, int retainedFiles);

    IOperationJournal CreateJournal(string path, long maxBytes, int retainedFiles);

    ICrashLog CreateCrashLog(string path, long maxBytes, int retainedFiles, int maximumLines);

    ISingleInstance CreateSingleInstance(string socketPath);

    ISystemNotifier CreateNotifier(string application);

    void PrepareStateDirectory(string path);
}
