// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

public sealed record NotificationOptions
{
    public static NotificationOptions Default { get; } = new();

    public TimeSpan ToastDuration
    {
        get => _toastDuration;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero);
            _toastDuration = value;
        }
    }

    private readonly TimeSpan _toastDuration = TimeSpan.FromSeconds(4);

    public NotificationPlacement ToastPlacement { get; init; } = NotificationPlacement.BottomRight;

    public bool IsToastStretched { get; init; }

    public bool IsToastDismissible { get; init; } = true;

    public bool IsBannerDismissible { get; init; } = true;
}
