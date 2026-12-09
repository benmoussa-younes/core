// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.UI.Hosting;

public static class PlatformSelection
{
    public const string WaylandDisplayVariable = "WAYLAND_DISPLAY";

    public const string DisableWaylandVariable = "CORE_DISABLE_WAYLAND";

    public static GraphicsBackend FromEnvironment()
    {
        if (OperatingSystem.IsWindows())
        {
            return GraphicsBackend.Win32;
        }

        if (OperatingSystem.IsMacOS())
        {
            return GraphicsBackend.MacOS;
        }

        return Select(
            OperatingSystem.IsLinux(),
            Environment.GetEnvironmentVariable(WaylandDisplayVariable),
            Environment.GetEnvironmentVariable(DisableWaylandVariable) is not null);
    }

    public static GraphicsBackend Select(bool isLinux, string? waylandDisplay, bool waylandDisabled)
    {
        if (!isLinux || waylandDisabled || string.IsNullOrEmpty(waylandDisplay))
        {
            return GraphicsBackend.X11;
        }

        return GraphicsBackend.Wayland;
    }
}
