// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Threading;

namespace Core.UI.Hosting;

internal interface IUiDispatcher
{
    bool CheckAccess();

    void VerifyAccess();

    void Post(Action action);

    bool IsAvailable { get; }
}

internal sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    private volatile bool _shuttingDown;

    private AvaloniaUiDispatcher()
    {
        Dispatcher.UIThread.ShutdownStarted += (_, _) => _shuttingDown = true;
    }

    public static AvaloniaUiDispatcher Instance { get; } = new();

    public bool CheckAccess() => Dispatcher.UIThread.CheckAccess();

    public void VerifyAccess() => Dispatcher.UIThread.VerifyAccess();

    public void Post(Action action) => Dispatcher.UIThread.Post(action);

    public bool IsAvailable => !_shuttingDown;
}

internal static class UiServices
{
    internal static IUiDispatcher Dispatcher { get; set; } = AvaloniaUiDispatcher.Instance;
}
