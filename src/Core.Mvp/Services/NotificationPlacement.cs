// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@pm.me>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Mvp.Services;

// WHY: BottomRight keeps the zero value so an option built without a placement keeps the v0.4.1 corner.
/// <summary>Where the shell stacks the transient toasts.</summary>
public enum NotificationPlacement
{
    /// <summary>The bottom-right corner, the v0.4.1 placement.</summary>
    BottomRight,

    /// <summary>The top centre, beneath the banner.</summary>
    TopCenter,
}
