// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public readonly struct UnixMaskScope : IDisposable
{
    private readonly UnixFileMode _previous;
    private readonly bool _entered;

    private UnixMaskScope(UnixFileMode previous)
    {
        _previous = previous;
        _entered = true;
    }

    public UnixFileMode Previous => _previous;

    public static UnixMaskScope Enter(UnixFileMode mask)
    {
        return new UnixMaskScope(UnixProcessMask.Replace(mask));
    }

    public void Dispose()
    {
        if (!_entered)
        {
            return;
        }

        _ = UnixProcessMask.Replace(_previous);
    }
}
