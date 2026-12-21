// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Platform;
using Core.UI.Platform;

namespace Core.UI.Tests;

public sealed class PortalWindowIdentityTests
{
    [Fact]
    public void An_x11_handle_becomes_the_portal_parent_string()
    {
        Assert.Equal("x11:1A2B", PortalWindowIdentity.FromHandle(new FakeHandle(0x1A2B, "XID")));
        Assert.Equal("x11:1A2B", PortalWindowIdentity.FromHandle(new FakeHandle(0x1A2B, "xid")));
    }

    [Fact]
    public void A_missing_or_non_x11_handle_has_no_parent_string()
    {
        Assert.Equal(string.Empty, PortalWindowIdentity.FromHandle(null));
        Assert.Equal(string.Empty, PortalWindowIdentity.FromHandle(new FakeHandle(12, "wl_surface")));
        Assert.Equal(string.Empty, PortalWindowIdentity.FromHandle(new FakeHandle(0, "XID")));
        Assert.Equal(string.Empty, PortalWindowIdentity.FromHandle(new FakeHandle(-1, "XID")));
    }

    private sealed record FakeHandle(nint Handle, string? HandleDescriptor) : IPlatformHandle;
}
