// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Core.UI.Hosting;

namespace Core.UI.Showcase;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        CoreAppBuilder.Configure<App>("core-ui-showcase").StartWithClassicDesktopLifetime(args);
}
