// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Core.Mvp.Models;
using Core.UI.Chrome;
using Core.UI.Tray;

namespace Core.UI.IntegrationTests;

[Collection("desktop")]
public sealed class PlatformIntegrationTests
{
    [GuiFact]
    public async Task The_window_reports_a_screen_and_lays_out_inside_it()
    {
        var (screens, width, height) = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var window = CreateWindow();
            window.Show();
            var all = window.Screens.All;
            var size = window.ClientSize;
            window.Close();
            return (all.Count, size.Width, size.Height);
        });

        Assert.True(screens > 0, "the compositor reported no screen");
        Assert.True(width > 0 && height > 0, $"client size={width}x{height}");
    }

    [GuiFact]
    public async Task An_off_screen_placement_is_brought_back_onto_a_screen()
    {
        var position = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var window = CreateWindow();
            window.Show();

            window.ApplyPlacement(new WindowPlacement(100_000, 100_000, 800, 600));

            var point = window.Position;
            window.Close();
            return point;
        });

        Assert.True(position.X < 100_000, $"position={position}");
        Assert.True(position.Y < 100_000, $"position={position}");
    }

    [GuiFact]
    public async Task The_clipboard_round_trips_through_the_real_backend()
    {
        var (written, read) = await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = CreateWindow();
            window.Show();

            var clipboard = window.Clipboard!;
            await clipboard.SetTextAsync("integration probe");
            var value = await clipboard.TryGetTextAsync();
            window.Close();
            return (true, value);
        });

        Assert.True(written);
        Assert.Equal("integration probe", read);
    }

    [GuiFact]
    public async Task The_tray_icon_is_registered_on_the_application()
    {
        var registered = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var tray = new TrayService(icon: null, activated: _ => { });
            tray.Show("Core", Core.Mvp.Presentation.CommandSet.Empty);

            var icons = Avalonia.Controls.TrayIcon.GetIcons(Avalonia.Application.Current!);
            var contains = icons?.Count > 0;
            tray.Dispose();
            return contains;
        });

        Assert.True(registered, "the tray icon was not registered");
    }

    [GuiFact]
    public async Task The_window_renders_a_frame()
    {
        var (pixelSize, pngLength) = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var window = CreateWindow();
            window.Show();
            window.UpdateLayout();

            var size = new PixelSize(
                Math.Max(1, (int)window.ClientSize.Width),
                Math.Max(1, (int)window.ClientSize.Height));

            using var target = new RenderTargetBitmap(size, new Vector(96, 96));
            target.Render(window);

            using var stream = new MemoryStream();
            target.Save(stream, PngBitmapEncoderOptions.Default);
            window.Close();
            return (target.PixelSize, stream.Length);
        });

        Assert.True(pixelSize.Width > 0 && pixelSize.Height > 0, $"pixelSize={pixelSize}");
        Assert.True(pngLength > 100, $"pngLength={pngLength}");
    }

    private static CoreWindow CreateWindow() => new(new TrayService(icon: null, activated: _ => { }));
}
