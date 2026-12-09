// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

namespace Core.Platform.Linux.Tests;

public sealed class AtomicFilePermissionReproTests
{
    private const UnixFileMode OwnerOnly =
        UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode WorldReadable =
        UnixFileMode.UserRead | UnixFileMode.UserWrite |
        UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private const UnixFileMode GroupReadableDirectory =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
        UnixFileMode.GroupRead | UnixFileMode.GroupExecute;

    [Fact]
    public void AnOwnerOnlyCommitOverAnExistingWorldReadableFileLeavesItOwnerOnly()
    {
        using var temp = new TempDirectory();
        var target = temp.WriteFile("settings.json", "{}");
        File.SetUnixFileMode(target, WorldReadable);

        var created = new LinuxAtomicFileWriterFactory()
            .Create(target, new AtomicFileOptions { OwnerOnly = true });

        Assert.True(created.IsSuccess);
        using (var writer = created.Value)
        {
            writer.Stream.Write("{\"theme\":\"Dark\"}"u8);
            Assert.True(writer.Commit().IsSuccess);
        }

        Assert.Equal(OwnerOnly, File.GetUnixFileMode(target));
    }

    [Fact]
    public void EnsureDirectoryKeepsAPreExistingGroupReadableDirectory()
    {
        using var temp = new TempDirectory();
        var state = temp.CreateDirectory("state");
        File.SetUnixFileMode(state, GroupReadableDirectory);

        new LinuxAtomicFileWriterFactory().EnsureDirectory(state, ownerOnly: true);

        Assert.Equal(GroupReadableDirectory, File.GetUnixFileMode(state));
    }

    [Fact]
    public void EnsureDirectoryDoesNotTightenADirectoryOwnedByAnotherUser()
    {
        if (Environment.IsPrivilegedProcess)
        {
            Assert.Skip("The case needs an unprivileged process.");
        }

        new LinuxAtomicFileWriterFactory().EnsureDirectory("/proc/sys", ownerOnly: true);
    }

    [Fact]
    public void TryStatRefusesAPathWithAnEmbeddedNul()
    {
        using var temp = new TempDirectory();
        var real = temp.WriteFile("real.txt", "x");

        Assert.Throws<ArgumentException>(
            () => LinuxFileSystem.TryStat(string.Concat(real, "\0", "/../../etc/shadow"), out _));
    }
}
