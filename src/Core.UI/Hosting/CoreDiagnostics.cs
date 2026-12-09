// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Diagnostics;
using Core.Paths;
using Core.Primitives;
using Core.Results;
using Core.Security;

namespace Core.UI.Hosting;

public sealed class CoreDiagnostics : IDisposable
{
    private readonly IApplicationLogger _logger;
    private readonly IOperationJournal _journal;
    private readonly ICrashLog _crashLog;
    private int _disposed;

    private CoreDiagnostics(
        PathSet directories,
        ApplicationPaths paths,
        IApplicationLogger logger,
        IOperationJournal journal,
        ICrashLog crashLog)
    {
        Directories = directories;
        Paths = paths;
        _logger = logger;
        _journal = journal;
        _crashLog = crashLog;
    }

    public PathSet Directories { get; }

    public ApplicationPaths Paths { get; }

    public IApplicationLogger Logger => _logger;

    public IOperationJournal Journal => _journal;

    public ICrashLog CrashLog => _crashLog;

    public static Result<CoreDiagnostics> Create(CoreHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Platform?.HostServices is null)
        {
            return Result<CoreDiagnostics>.Failure(new CoreError(
                CoreErrorCodes.HostPlatformRequired,
                "Diagnostics need an explicit platform composition; the caller supplies CorePlatform."));
        }

        var resolved = options.Platform.Paths.Resolve();

        return resolved.TryGetError(out var error)
            ? Result<CoreDiagnostics>.Failure(error)
            : Create(resolved.Value, options);
    }

    public static Result<CoreDiagnostics> Create(PathSet directories, CoreHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(directories);
        ArgumentNullException.ThrowIfNull(options);

        if (options.Platform?.HostServices is not { } services)
        {
            return Result<CoreDiagnostics>.Failure(new CoreError(
                CoreErrorCodes.HostPlatformRequired,
                "Diagnostics need an explicit platform composition; the caller supplies CorePlatform."));
        }

        if (options.LogMaxBytes <= 0 || options.RetainedFiles <= 0 || options.CrashMaximumLines <= 0)
        {
            return Result<CoreDiagnostics>.Failure(new CoreError(
                CoreErrorCodes.HostInvalidOptions,
                "The log size, the retained archive count and the crash line count must be positive."));
        }

        var paths = ApplicationPaths.Create(directories, options.Vendor, options.Application);

        if (paths.TryGetError(out var pathError))
        {
            return Result<CoreDiagnostics>.Failure(pathError);
        }

        IApplicationLogger? logger = null;
        IOperationJournal? journal = null;
        ICrashLog? crashLog = null;

        try
        {
            services.PrepareStateDirectory(paths.Value.StateDirectory);

            logger = services.CreateLogger(
                paths.Value.ApplicationLogFile,
                options.LogMaxBytes,
                options.RetainedFiles);
            journal = services.CreateJournal(
                paths.Value.OperationJournalFile,
                options.LogMaxBytes,
                options.RetainedFiles);
            crashLog = services.CreateCrashLog(
                paths.Value.CrashLogFile,
                options.LogMaxBytes,
                options.RetainedFiles,
                options.CrashMaximumLines);

            return Result<CoreDiagnostics>.Success(
                new CoreDiagnostics(directories, paths.Value, logger, journal, crashLog));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
            PlatformNotSupportedException or ArgumentException)
        {
            DisposeAll(logger, journal, crashLog);

            return Result<CoreDiagnostics>.Failure(new CoreError(
                CoreErrorCodes.HostStateUnwritable,
                $"The state directory '{PathRedaction.ForMessage(paths.Value.StateDirectory)}' could not be created."));
        }
    }

    public void Report(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        _crashLog.Write(exception, "application");
        _logger.Log(
            LogLevel.Error,
            string.Concat(
                "unhandled exception: ",
                LogRedaction.SingleLine(
                    PathRedaction.Scrub(SecretRedaction.Scrub(exception.Message)), 2_048)));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        try
        {
            _journal.Dispose();
        }
        finally
        {
            try
            {
                _logger.Dispose();
            }
            finally
            {
                _crashLog.Dispose();
            }
        }
    }

    private static void DisposeAll(
        IApplicationLogger? logger,
        IOperationJournal? journal,
        ICrashLog? crashLog)
    {
        try
        {
            journal?.Dispose();
        }
        finally
        {
            try
            {
                logger?.Dispose();
            }
            finally
            {
                crashLog?.Dispose();
            }
        }
    }
}
