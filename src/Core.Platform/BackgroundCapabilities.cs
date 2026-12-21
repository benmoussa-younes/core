// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform;

public sealed record BackgroundCapabilities(
    bool PortalAvailable,
    uint PortalVersion,
    bool BackgroundSupported,
    bool AutostartSupported,
    bool StatusSupported,
    bool TrayAvailable,
    bool NotificationsAvailable);
