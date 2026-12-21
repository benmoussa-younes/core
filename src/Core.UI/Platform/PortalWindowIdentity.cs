// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Platform;

namespace Core.UI.Platform;

public static class PortalWindowIdentity
{
    public static string FromWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return FromHandle(window.TryGetPlatformHandle());
    }

    public static string FromHandle(IPlatformHandle? handle)
    {
        if (handle is null ||
            !string.Equals(handle.HandleDescriptor, "XID", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        var value = handle.Handle.ToInt64();
        return value <= 0
            ? string.Empty
            : string.Concat("x11:", value.ToString("X", CultureInfo.InvariantCulture));
    }
}
