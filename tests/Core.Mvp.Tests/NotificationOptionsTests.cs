// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Mvp.Services;

namespace Core.Mvp.Tests;

public sealed class NotificationOptionsTests
{
    [Fact]
    public void The_default_options_reproduce_the_release()
    {
        var options = NotificationOptions.Default;

        Assert.Equal(TimeSpan.FromSeconds(4), options.ToastDuration);
        Assert.Equal(NotificationPlacement.BottomRight, options.ToastPlacement);
        Assert.False(options.IsToastStretched);
        Assert.True(options.IsToastDismissible);
        Assert.True(options.IsBannerDismissible);
        Assert.Equal(options, new NotificationOptions());
    }

    [Fact]
    public void A_zero_duration_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _ = new NotificationOptions { ToastDuration = TimeSpan.Zero });
    }

    [Fact]
    public void A_negative_duration_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _ = new NotificationOptions { ToastDuration = TimeSpan.FromSeconds(-1) });
    }
}
