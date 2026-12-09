// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using System.Text.RegularExpressions;
using Core.Mvp.Composition;
using Core.Mvp.Services;

namespace Core.Tests;

public sealed class PlacementTests
{
    private const int ExpectedAssemblyCount = 8;

    private static readonly IReadOnlyDictionary<string, string> FilenameExceptions =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["IPresenterOfT.cs"] = "IPresenter",
        };

    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly string SourceRoot = Path.Combine(RepositoryRoot, "src");

    private static readonly Regex NamespaceDeclaration = new(
        @"^namespace[ \t]+(?<ns>[A-Za-z_][A-Za-z0-9_.]*)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex NamedTypeDeclaration = new(
        @"^(?<access>public|internal)[ \t]+(?:(?:sealed|static|abstract|readonly|partial|unsafe)[ \t]+)*(?:class|record(?:[ \t]+(?:class|struct))?|struct|interface|enum)[ \t]+(?<name>[A-Za-z_][A-Za-z0-9_]*)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex DelegateDeclaration = new(
        @"^(?<access>public|internal)[ \t]+(?:(?:sealed|static|abstract|readonly|partial|unsafe)[ \t]+)*delegate[ \t]+[^\s]+[ \t]+(?<name>[A-Za-z_][A-Za-z0-9_]*)",
        RegexOptions.Multiline | RegexOptions.Compiled);

    [Fact]
    public void Hosts_live_in_Mvp_Composition()
    {
        Assert.Equal("Core.Mvp.Composition", typeof(IApplicationHost).Namespace);
        Assert.Equal("Core.Mvp.Composition", typeof(IViewHost).Namespace);
        Assert.Equal("Core.Mvp.Composition", typeof(INavigationHost).Namespace);
    }

    [Fact]
    public void Service_contracts_live_in_Mvp_Services()
    {
        Assert.Equal("Core.Mvp.Services", typeof(IService).Namespace);
        Assert.Equal("Core.Mvp.Services", typeof(IDialogService).Namespace);
        Assert.Equal("Core.Mvp.Services", typeof(INotificationService).Namespace);
        Assert.Equal("Core.Mvp.Services", typeof(ITrayService).Namespace);
    }

    [Fact]
    public void Source_holds_exactly_the_target_assemblies()
    {
        var assemblies = Directory.GetDirectories(SourceRoot)
            .Where(directory => Directory.EnumerateFiles(directory, "*.csproj").Any())
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(ExpectedAssemblyCount, assemblies.Length);
    }

    [Fact]
    public void Every_source_file_namespace_matches_its_folder()
    {
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles())
        {
            var match = NamespaceDeclaration.Match(File.ReadAllText(file));
            if (!match.Success)
            {
                violations.Add($"{Relative(file)}: no namespace declaration");
                continue;
            }

            var expected = ExpectedNamespace(file);
            var actual = match.Groups["ns"].Value;
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                violations.Add($"{Relative(file)}: namespace {actual} (expected {expected})");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Every_source_file_declares_at_most_one_public_type()
    {
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles())
        {
            var publicTypes = TypeDeclarations(file)
                .Where(declaration => declaration.IsPublic)
                .Select(declaration => declaration.Name)
                .ToArray();
            if (publicTypes.Length > 1)
            {
                violations.Add($"{Relative(file)}: {publicTypes.Length} public types ({string.Join(", ", publicTypes)})");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Every_source_file_is_named_after_a_declared_type()
    {
        var violations = new List<string>();

        foreach (var file in EnumerateSourceFiles())
        {
            var declarations = TypeDeclarations(file);
            var publicTypes = declarations
                .Where(declaration => declaration.IsPublic)
                .Select(declaration => declaration.Name)
                .ToArray();
            if (publicTypes.Length > 1)
            {
                continue;
            }

            var expectedNames = publicTypes.Length == 1
                ? publicTypes
                : declarations.Select(declaration => declaration.Name).ToArray();

            var actualName = Path.GetFileNameWithoutExtension(file);
            if (expectedNames.Contains(actualName, StringComparer.Ordinal))
            {
                continue;
            }

            if (expectedNames.Length > 0 &&
                FilenameExceptions.TryGetValue(Path.GetFileName(file), out var allowed) &&
                expectedNames.Contains(allowed, StringComparer.Ordinal))
            {
                continue;
            }

            violations.Add($"{Relative(file)}: file name {actualName} (declared {string.Join(", ", expectedNames)})");
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    private static IEnumerable<string> EnumerateSourceFiles() =>
        Directory.EnumerateFiles(SourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(file => !IsBuildOutput(file));

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar)
            .Any(segment => segment is "obj" or "bin");

    private static IReadOnlyList<TypeDeclaration> TypeDeclarations(string file)
    {
        var text = File.ReadAllText(file);
        var declarations = new List<TypeDeclaration>();
        foreach (Match match in NamedTypeDeclaration.Matches(text))
        {
            declarations.Add(ToDeclaration(match));
        }

        foreach (Match match in DelegateDeclaration.Matches(text))
        {
            declarations.Add(ToDeclaration(match));
        }

        return declarations;
    }

    private static TypeDeclaration ToDeclaration(Match match) =>
        new(match.Groups["name"].Value,
            string.Equals(match.Groups["access"].Value, "public", StringComparison.Ordinal));

    private readonly record struct TypeDeclaration(string Name, bool IsPublic);

    private static string ExpectedNamespace(string file)
    {
        var segments = Path.GetRelativePath(SourceRoot, file)
            .Split(Path.DirectorySeparatorChar);
        var assembly = segments[0];
        var folders = segments[1..^1];

        return folders.Length == 0
            ? assembly
            : assembly + "." + string.Join('.', folders);
    }

    private static string Relative(string file) =>
        Path.GetRelativePath(RepositoryRoot, file);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "Core.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException(
                "Core.slnx was not found above the test output directory.");
    }
}
