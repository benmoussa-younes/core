// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.UI.Hosting;
namespace Core.UI.Chrome;

public static class ClientDecorationSelection
{
    public const string ForceVariable = "CORE_FORCE_CSD";

    public static bool ShouldUseClientSideDecorations(bool requested, GraphicsBackend backend, bool force)
    {
        return requested && (backend == GraphicsBackend.Wayland || force);
    }

    public static bool FromEnvironment(bool requested, GraphicsBackend backend)
    {
        return ShouldUseClientSideDecorations(
            requested,
            backend,
            Environment.GetEnvironmentVariable(ForceVariable) is not null);
    }
}
