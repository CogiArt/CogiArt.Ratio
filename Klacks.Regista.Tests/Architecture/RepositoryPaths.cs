// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Paths of the repository for the guard tests. The API sources include the Klacks.Common API library (submodule), because it is
/// compiled into the Regista API and must keep the same rules (no send code, no outbound HTTP outside the listed files).
/// </summary>
internal static class RepositoryPaths
{
    internal const string ApiProjectFolder = "Klacks.Regista.Api";
    internal const string TestsProjectFolder = "Klacks.Regista.Tests";
    internal static readonly string[] CommonApiProjectFolder = ["common", "Klacks.Common", "Klacks.Common.Api"];
    private static readonly string[] ExcludedSegments = ["bin", "obj", "Migrations"];

    internal static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, ApiProjectFolder)))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            throw new InvalidOperationException("Repository root not found above the test directory.");
        }

        return directory.FullName;
    }

    internal static string ApiRoot() => Path.Combine(RepositoryRoot(), ApiProjectFolder);

    internal static string TestsRoot() => Path.Combine(RepositoryRoot(), TestsProjectFolder);

    internal static string CommonApiRoot() => Path.Combine([RepositoryRoot(), .. CommonApiProjectFolder]);

    internal static IEnumerable<string> ApiSourceFiles() => SourceFiles(ApiRoot()).Concat(SourceFiles(CommonApiRoot()));

    internal static IEnumerable<string> OwnApiSourceFiles() => SourceFiles(ApiRoot());

    internal static IEnumerable<string> TestSourceFiles() => SourceFiles(TestsRoot());

    internal static IEnumerable<string> AllSourceFiles() => ApiSourceFiles().Concat(TestSourceFiles());

    private static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path
                .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(segment => ExcludedSegments.Contains(segment)));

    internal static string Relative(string path) => Path.GetRelativePath(ApiRoot(), path).Replace('\\', '/');
}
