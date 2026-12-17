// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Core.Mvp.Services;
using Core.UI.Adwaita;
using Core.UI.Notifications;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class NotificationHostTests
{
    [Theory]
    [InlineData(MessageSeverity.Information, "PrimaryBrush")]
    [InlineData(MessageSeverity.Success, "SuccessBrush")]
    [InlineData(MessageSeverity.Warning, "WarningBrush")]
    [InlineData(MessageSeverity.Error, "ErrorBrush")]
    public async Task The_tone_follows_the_severity(MessageSeverity severity, string token)
    {
        var (tone, expected) = await Headless.Dispatch(() =>
            (NotificationHost.Tone(severity), ThemeBrushes.Resolve(token)));

        Assert.Same(expected, tone);
    }

    [Fact]
    public void A_fresh_host_is_quiet()
    {
        var host = new NotificationHost();

        Assert.Equal(0, host.ToastCount);
        Assert.False(host.IsBannerOpen);
        Assert.Equal(TimeSpan.FromSeconds(4), host.ToastDuration);

        host.Expire();

        Assert.Equal(0, host.ToastCount);
    }

    [Fact]
    public void It_shows_and_dismisses_a_banner()
    {
        var host = new NotificationHost();

        host.Banner("failed", MessageSeverity.Error);
        Assert.True(host.IsBannerOpen);

        host.DismissBanner();
        Assert.False(host.IsBannerOpen);
    }

    [Fact]
    public async Task The_banner_sits_on_the_surface_with_a_severity_accent()
    {
        var (background, border, surface, tone) = await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            host.Banner("failed", MessageSeverity.Error);

            return (
                host.BannerView.Background,
                host.BannerView.BorderBrush,
                ThemeBrushes.Resolve("SurfaceRaisedBrush"),
                NotificationHost.Tone(MessageSeverity.Error));
        });

        Assert.Same(surface, background);
        Assert.Same(tone, border);
    }

    [Fact]
    public async Task Applying_the_theme_keeps_the_severity_accent()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            host.Banner("warned", MessageSeverity.Warning);
            host.ApplyTheme();

            Assert.Same(ThemeBrushes.Resolve("SurfaceRaisedBrush"), host.BannerView.Background);
            Assert.Same(NotificationHost.Tone(MessageSeverity.Warning), host.BannerView.BorderBrush);
        });
    }

    [Fact]
    public async Task A_detached_host_stops_its_toast_timer()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            var window = new global::Avalonia.Controls.Window { Content = host };
            window.Show();

            host.Show("saved", MessageSeverity.Success);
            window.Close();

            Assert.Equal(1, host.ToastCount);
        });
    }

    [Fact]
    public void Null_messages_are_rejected()
    {
        var host = new NotificationHost();

        Assert.Throws<ArgumentNullException>(() => host.Show(null!, MessageSeverity.Information));
        Assert.Throws<ArgumentNullException>(() => host.Banner(null!, MessageSeverity.Error));
    }

    [Fact]
    public async Task It_shows_and_expires_toasts()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();

            host.Show("saved", MessageSeverity.Success);
            host.Show("warned", MessageSeverity.Warning);

            Assert.Equal(2, host.ToastCount);

            host.Expire();

            Assert.Equal(0, host.ToastCount);
        });
    }

    [Fact]
    public async Task The_toast_stack_sits_at_the_top_centre_when_configured()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            host.Show("saved", MessageSeverity.Success);
            var live = host.ToastViews[0];

            host.Options = NotificationOptions.Default with { ToastPlacement = NotificationPlacement.TopCenter };

            Assert.Equal(HorizontalAlignment.Center, host.ToastStack.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Top, host.ToastStack.VerticalAlignment);
            Assert.Same(live, host.ToastViews[0]);
        });
    }

    [Fact]
    public async Task A_stretched_toast_fills_the_width_up_to_the_maximum()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost
            {
                Options = NotificationOptions.Default with { IsToastStretched = true },
            };

            host.Show(new string('x', 400), MessageSeverity.Information);
            host.Measure(new Size(2000, 600));
            host.Arrange(new Rect(0, 0, 2000, 600));

            var width = host.ToastViews[0].Bounds.Width;

            Assert.True(width <= NotificationHost.MaxToastWidth, $"The toast outgrew the maximum: {width}.");
            Assert.True(width >= NotificationHost.MaxToastWidth * 0.9, $"The toast did not stretch: {width}.");
        });
    }

    [Fact]
    public async Task A_dismissible_banner_closes_from_its_button()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost
            {
                Options = NotificationOptions.Default with { IsBannerDismissible = true },
            };

            host.Banner("failed", MessageSeverity.Error);

            Assert.True(host.BannerDismissButton.IsVisible);
            Assert.Equal("Dismiss the message", AutomationProperties.GetName(host.BannerDismissButton));

            host.BannerDismissButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.False(host.IsBannerOpen);
        });
    }

    [Fact]
    public void A_default_banner_has_a_close_button()
    {
        var host = new NotificationHost();

        host.Banner("failed", MessageSeverity.Error);

        Assert.True(host.BannerDismissButton.IsVisible);
    }

    [Fact]
    public async Task A_default_toast_has_a_dismiss_glyph_that_closes_it()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            host.Show("saved", MessageSeverity.Success);

            var dismiss = host.ToastDismissButtons[0];

            Assert.True(dismiss.IsVisible);
            Assert.Equal("Dismiss the notification", AutomationProperties.GetName(dismiss));

            dismiss.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal(0, host.ToastCount);
        });
    }

    [Fact]
    public async Task A_toast_dismiss_glyph_can_be_disabled()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost
            {
                Options = NotificationOptions.Default with { IsToastDismissible = false },
            };
            host.Show("saved", MessageSeverity.Success);

            Assert.False(host.ToastDismissButtons[0].IsVisible);
        });
    }

    [Fact]
    public async Task Changing_the_toast_dismiss_option_updates_live_toasts()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            host.Show("saved", MessageSeverity.Success);

            host.Options = NotificationOptions.Default with { IsToastDismissible = false };

            Assert.False(host.ToastDismissButtons[0].IsVisible);
        });
    }
}
