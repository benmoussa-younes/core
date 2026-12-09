// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;
using Core.Diagnostics;
using Core.Execution;
using Core.Notifications;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public sealed class NotifySendNotifier : ISystemNotifier
{
    private const string Executable = "notify-send";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly IProcessRunner _runner;
    private readonly string _applicationName;

    public NotifySendNotifier(IProcessRunner runner, string applicationName = "Core")
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);

        _runner = runner;
        _applicationName = applicationName;
    }

    public async ValueTask NotifyAsync(string title, string body, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(body);

        try
        {
            _ = await _runner
                .RunAsync(
                    new ProcessRequest(
                        Executable,
                        [
                            "--app-name",
                            LogRedaction.SingleLine(_applicationName, 128),
                            "--",
                            LogRedaction.SingleLine(title, 256),
                            LogRedaction.SingleLine(body, 4_096),
                        ],
                        Timeout: Timeout),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
