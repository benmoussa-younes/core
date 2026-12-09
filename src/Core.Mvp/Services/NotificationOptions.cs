// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

/// <summary>
/// Shapes the transient toasts and the persistent banner. The defaults reproduce
/// v0.4.1: a four-second toast in the bottom-right corner and a banner without a
/// close button.
/// </summary>
public sealed record NotificationOptions
{
    /// <summary>The options that reproduce v0.4.1.</summary>
    public static NotificationOptions Default { get; } = new();

    /// <summary>The time a toast stays on screen before it disappears.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is zero or negative.</exception>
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

    /// <summary>Where the toast stack sits.</summary>
    public NotificationPlacement ToastPlacement { get; init; } = NotificationPlacement.BottomRight;

    /// <summary>
    /// Whether a toast stretches to the width of the window, up to the shell's
    /// maximum, instead of hugging its message.
    /// </summary>
    public bool IsToastStretched { get; init; }

    /// <summary>Whether the banner carries a close button the operator can press.</summary>
    public bool IsBannerDismissible { get; init; }
}
