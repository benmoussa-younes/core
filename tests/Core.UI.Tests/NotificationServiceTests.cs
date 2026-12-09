// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;
using Core.UI.Notifications;

namespace Core.UI.Tests;

[Collection("headless")]
public sealed class NotificationServiceTests
{
    [Fact]
    public async Task It_drives_the_host()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            var service = new NotificationService(host);

            service.Toast("hello");
            Assert.Equal(1, host.ToastCount);

            service.Banner("bad");
            Assert.True(host.IsBannerOpen);

            service.DismissBanner();
            Assert.False(host.IsBannerOpen);
        });
    }

    [Fact]
    public void A_null_host_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new NotificationService(null!));
    }

    [Fact]
    public async Task It_forwards_the_options_to_the_host()
    {
        await Headless.Dispatch(() =>
        {
            var host = new NotificationHost();
            var service = new NotificationService(host);
            var options = NotificationOptions.Default with { ToastDuration = TimeSpan.FromSeconds(8) };

            service.Options = options;

            Assert.Same(options, host.Options);
            Assert.Same(options, service.Options);
        });
    }

    [Fact]
    public void A_null_option_set_is_rejected()
    {
        var service = new NotificationService(new NotificationHost());

        Assert.Throws<ArgumentNullException>(() => service.Options = null!);
    }
}
