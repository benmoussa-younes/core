// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Core.Platform.Linux;

namespace Core.IO.Tests;

[CollectionDefinition("process-umask", DisableParallelization = true)]
public sealed class ProcessUmaskCollection
{
}

[Collection("process-umask")]
public sealed class AtomicFileWriterUmaskTests
{
    private const UnixFileMode AllPermissions =
        UnixFileMode.UserRead | UnixFileMode.UserWrite |
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
        UnixFileMode.OtherRead | UnixFileMode.OtherWrite;

    private const uint Umask0077 = 0b000_111_111;

    [Fact]
    public void ANewTargetRespectsTheProcessUmask()
    {
        using var temp = new TempDirectory();
        var target = temp.FullPath("artifact.ndjson");

        var previous = SetProcessUmask(Umask0077);

        try
        {
            using (var writer = new AtomicFileWriter(target, AllPermissions))
            {
                writer.Stream.Write("x"u8);
                Assert.True(writer.Commit().IsSuccess);
            }
        }
        finally
        {
            _ = SetProcessUmask(previous);
        }

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(target));
    }

    private static uint SetProcessUmask(uint mask) => (uint)UnixProcessMask.Replace((UnixFileMode)mask);
}
