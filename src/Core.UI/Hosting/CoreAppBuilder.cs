// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;

namespace Core.UI.Hosting;

public static class CoreAppBuilder
{
    public static AppBuilder Configure<TApp>()
        where TApp : Application, new()
    {
        return Configure<TApp>(PlatformSelection.FromEnvironment());
    }

    public static AppBuilder Configure<TApp>(string appId)
        where TApp : Application, new()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);

        return Configure<TApp>(PlatformSelection.FromEnvironment())
            .With(new X11PlatformOptions { WmClass = appId })
            .LogToTrace();
    }

    public static AppBuilder Configure<TApp>(GraphicsBackend backend, bool allowFallback = true)
        where TApp : Application, new()
    {
        var builder = AppBuilder.Configure<TApp>()
            .UsePlatformDetect()
            .WithInterFont();

        return backend == GraphicsBackend.Wayland
            ? allowFallback ? builder.UseWaylandWithFallback() : builder.UseWayland()
            : builder;
    }
}
