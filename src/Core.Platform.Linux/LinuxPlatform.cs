// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public static class LinuxPlatform
{
    public static CorePlatform Create(IPathResolver paths) =>
        new(paths, new LinuxCoreHostServices());
}
