// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Runtime.Versioning;

namespace Core.Platform.Linux;

[SupportedOSPlatform("linux")]
public static class UnixProcessMask
{
    private const uint PermissionBits = 0x1FF;

    public static UnixFileMode Replace(UnixFileMode mask)
    {
        if (!OperatingSystem.IsLinux())
        {
            return mask;
        }

        return (UnixFileMode)(Interop.Umask((uint)mask) & PermissionBits);
    }

    public static bool TryRead(out UnixFileMode mask)
    {
        mask = default;

        if (!OperatingSystem.IsLinux())
        {
            return false;
        }

        try
        {
            foreach (var line in File.ReadLines("/proc/self/status"))
            {
                if (!line.StartsWith("Umask:", StringComparison.Ordinal))
                {
                    continue;
                }

                var text = line["Umask:".Length..].Trim();

                try
                {
                    mask = (UnixFileMode)(Convert.ToUInt32(text, 8) & PermissionBits);
                    return true;
                }
                catch (FormatException)
                {
                    return false;
                }
                catch (OverflowException)
                {
                    return false;
                }
            }
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }
}
