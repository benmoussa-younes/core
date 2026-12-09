// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;
using System.Text;
using Core.Execution;
using Core.Primitives;
using Core.Results;


namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class SystemProcessRunner : IProcessRunner
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] TrustedDirectories =
        ["/usr/bin", "/bin", "/usr/sbin", "/sbin", "/usr/local/bin"];

    private static readonly string[] ForbiddenEnvironment =
        ["LD_PRELOAD", "LD_LIBRARY_PATH", "LD_AUDIT", "BASH_ENV", "ENV", "GCONV_PATH"];

    public async Task<Result<ProcessResult>> RunAsync(
        ProcessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FileName);
        ArgumentNullException.ThrowIfNull(request.Arguments);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.MaxOutputBytes);

        if (request.FileName.Contains('\0') ||
            request.Arguments.Any(static argument => argument.Contains('\0')) ||
            request.Environment?.Any(static pair =>
                pair.Key.Contains('\0') ||
                pair.Value.Contains('\0') ||
                ForbiddenEnvironment.Contains(pair.Key, StringComparer.OrdinalIgnoreCase)) == true)
        {
            throw new ArgumentException(
                "A process request cannot carry a NUL or a code-injection environment variable.",
                nameof(request));
        }

        var timeout = request.Timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        var executable = ResolveExecutable(request.FileName);
        if (executable is null)
        {
            return Result<ProcessResult>.Failure(new CoreError(
                CoreErrorCodes.ExecutionNotFound,
                $"'{PathRedaction.ForMessage(request.FileName)}' was not found as an executable in the trusted system directories."));
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = request.StandardInput is not null,
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (request.Environment is not null)
        {
            foreach (var (key, value) in request.Environment)
            {
                startInfo.Environment[key] = value;
            }
        }

        using var process = new System.Diagnostics.Process { StartInfo = startInfo };
        var startFailure = Start(process, executable);

        if (startFailure is not null)
        {
            return Result<ProcessResult>.Failure(startFailure);
        }

        var standardOutput = ReadCappedAsync(process.StandardOutput.BaseStream, request.MaxOutputBytes);
        var standardError = ReadCappedAsync(process.StandardError.BaseStream, request.MaxOutputBytes);
        var timedOut = false;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);

        try
        {
            if (request.StandardInput is not null)
            {
                try
                {
                    await process.StandardInput
                        .WriteAsync(request.StandardInput.AsMemory(), deadline.Token)
                        .ConfigureAwait(false);
                    await process.StandardInput.FlushAsync(deadline.Token).ConfigureAwait(false);
                    process.StandardInput.Close();
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    timedOut = true;
                }
                catch (OperationCanceledException)
                {
                    CancelProcess(process);
                    _ = await standardOutput.ConfigureAwait(false);
                    _ = await standardError.ConfigureAwait(false);
                    throw;
                }
                catch (IOException)
                {
                }
            }

            if (!timedOut)
            {
                try
                {
                    await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    timedOut = true;
                }
                catch (OperationCanceledException)
                {
                    CancelProcess(process);
                    _ = await standardOutput.ConfigureAwait(false);
                    _ = await standardError.ConfigureAwait(false);
                    throw;
                }
            }

            if (timedOut)
            {
                CancelProcess(process);
            }
            else
            {
                try
                {
                    await Task.WhenAll(standardOutput, standardError)
                        .WaitAsync(TimeSpan.FromSeconds(2), CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    TryClose(process.StandardOutput);
                    TryClose(process.StandardError);
                }
            }

            var output = await standardOutput.ConfigureAwait(false);
            var error = await standardError.ConfigureAwait(false);

            return Result<ProcessResult>.Success(new ProcessResult(
                process.HasExited ? process.ExitCode : -1,
                Encoding.UTF8.GetString(output.Bytes),
                Encoding.UTF8.GetString(error.Bytes),
                timedOut,
                output.Truncated || error.Truncated));
        }
        finally
        {
            if (timedOut || cancellationToken.IsCancellationRequested)
            {
                TryClose(process.StandardOutput);
                TryClose(process.StandardError);
            }
        }
    }

    private static void CancelProcess(System.Diagnostics.Process process)
    {
        Kill(process);
        TryClose(process.StandardOutput);
        TryClose(process.StandardError);

        try
        {
            if (process.StartInfo.RedirectStandardInput)
            {
                process.StandardInput.Close();
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or InvalidOperationException)
        {
        }
    }

    private static void TryClose(StreamReader reader)
    {
        try
        {
            reader.Close();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }
    }

    private static string? ResolveExecutable(string fileName)
    {
        if (fileName.Contains('/'))
        {
            return Path.IsPathRooted(fileName) ? fileName : null;
        }

        foreach (var directory in TrustedDirectories)
        {
            var candidate = Path.Combine(directory, fileName);

            if (LinuxFileSystem.TryStat(candidate, out var status) &&
                status.Type == LinuxFileType.RegularFile &&
                LinuxFileSystem.TryAccess(candidate, LinuxAccessMode.Execute))
            {
                return candidate;
            }
        }

        return null;
    }

    [ExcludeFromCodeCoverage(Justification = "Process.Start returns false only when the OS starts no process resource; with UseShellExecute=false it either starts or throws, so that arm cannot be provoked deterministically.")]
    private static CoreError? Start(System.Diagnostics.Process process, string executable)
    {
        try
        {
            if (!process.Start())
            {
                return new CoreError(
                    CoreErrorCodes.ExecutionStartFailed,
                    $"'{PathRedaction.ForMessage(executable)}' could not be started.");
            }

            return null;
        }
        catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            return new CoreError(
                CoreErrorCodes.ExecutionStartFailed,
                $"'{PathRedaction.ForMessage(executable)}' could not be started.");
        }
    }

    private static void Kill(System.Diagnostics.Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }

        _ = process.WaitForExit(5_000);
    }

    private static async Task<CapturedOutput> ReadCappedAsync(Stream stream, int maximumBytes)
    {
        var buffer = new byte[8_192];
        using var captured = new MemoryStream();
        var truncated = false;

        while (true)
        {
            int read;

            try
            {
                read = await stream.ReadAsync(buffer, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                break;
            }

            if (read == 0)
            {
                break;
            }

            if (captured.Length < maximumBytes)
            {
                var take = (int)Math.Min(read, maximumBytes - captured.Length);
                captured.Write(buffer, 0, take);
                truncated |= take < read;
            }
            else
            {
                truncated = true;
            }
        }

        return new CapturedOutput(captured.ToArray(), truncated);
    }

    private readonly record struct CapturedOutput(byte[] Bytes, bool Truncated);
}
