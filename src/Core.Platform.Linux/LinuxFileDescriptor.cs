// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Microsoft.Win32.SafeHandles;

namespace Core.Platform.Linux;

internal sealed class LinuxFileDescriptor : SafeHandleMinusOneIsInvalid
{
    internal LinuxFileDescriptor(int descriptor)
        : base(ownsHandle: true)
    {
        SetHandle(descriptor);
    }

    internal bool TryAddRef()
    {
        var added = false;

        try
        {
            DangerousAddRef(ref added);
        }
        catch (ObjectDisposedException)
        {
            return false;
        }

        return added;
    }

    protected override bool ReleaseHandle()
    {
        return Interop.Close((int)handle) == 0;
    }
}
