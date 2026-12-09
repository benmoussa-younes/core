// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;
using Core.UI.Hosting;

namespace Core.UI.Notifications;

internal sealed class NotificationService : INotificationService
{
    private readonly NotificationHost _host;

    public NotificationService(NotificationHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        _host = host;
    }

    public NotificationOptions Options
    {
        get => _host.Options;

        set
        {
            ArgumentNullException.ThrowIfNull(value);
            UiServices.Dispatcher.VerifyAccess();

            _host.Options = value;
        }
    }

    public void Toast(string message, MessageSeverity severity = MessageSeverity.Information)
    {
        ArgumentNullException.ThrowIfNull(message);
        UiServices.Dispatcher.VerifyAccess();

        _host.Show(message, severity);
    }

    public void Banner(string message, MessageSeverity severity = MessageSeverity.Error)
    {
        ArgumentNullException.ThrowIfNull(message);
        UiServices.Dispatcher.VerifyAccess();

        _host.Banner(message, severity);
    }

    public void DismissBanner()
    {
        UiServices.Dispatcher.VerifyAccess();

        _host.DismissBanner();
    }
}
