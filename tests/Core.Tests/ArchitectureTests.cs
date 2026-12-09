// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Reflection;
using Core.UI.Hosting;
using Core.Concurrency;
using Core.IO.Mapped;
using Core.Mvp.Services;
using Core.Primitives;
using Core.Serialization.Documents;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Core_is_a_leaf()
    {
        Assert.Empty(CoreReferences(typeof(ByteSize).Assembly));
    }

    [Fact]
    public void IO_depends_on_Core_and_Platform()
    {
        var references = CoreReferences(typeof(MappedFile).Assembly);

        Assert.Contains("Core", references);
        Assert.Contains("Core.Platform", references);
        Assert.DoesNotContain("Core.Mvp", references);
        Assert.DoesNotContain("Core.UI", references);
        Assert.DoesNotContain("Core.Serialization", references);
    }

    [Fact]
    public void Concurrency_is_a_leaf()
    {
        var references = CoreReferences(typeof(ConcurrencyContext).Assembly);

        Assert.Empty(references);
    }

    [Fact]
    public void Mvp_depends_on_Core_and_Platform()
    {
        var references = CoreReferences(typeof(IService).Assembly);

        Assert.Contains("Core", references);
        Assert.Contains("Core.Platform", references);
        Assert.DoesNotContain("Core.IO", references);
        Assert.DoesNotContain("Core.UI", references);
        Assert.DoesNotContain("Core.Serialization", references);
    }

    [Fact]
    public void Serialization_depends_on_Core_IO_and_Platform()
    {
        var references = CoreReferences(typeof(DataDocument).Assembly);

        Assert.Contains("Core", references);
        Assert.Contains("Core.IO", references);
        Assert.Contains("Core.Platform", references);
        Assert.DoesNotContain("Core.Mvp", references);
        Assert.DoesNotContain("Core.UI", references);
    }

    [Fact]
    public void Avalonia_depends_on_Mvp_and_Platform_not_Serialization()
    {
        var references = CoreReferences(typeof(CoreAppBuilder).Assembly);

        Assert.Contains("Core.Mvp", references);
        Assert.Contains("Core.Platform", references);
        Assert.DoesNotContain("Core.Platform.Linux", references);
        Assert.DoesNotContain("Core.IO", references);
        Assert.DoesNotContain("Core.Serialization", references);
        Assert.DoesNotContain("Core.Concurrency", references);
    }

    private static IReadOnlySet<string> CoreReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name == "Core" || name.StartsWith("Core.", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
}
