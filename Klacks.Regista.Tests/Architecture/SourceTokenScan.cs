// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Finds forbidden tokens in the API source outside the places that may name them.
/// </summary>
internal static class SourceTokenScan
{
    /// <param name="source">The file text</param>
    /// <param name="relativePath">The path below the API project, with forward slashes</param>
    /// <param name="tokens">The forbidden tokens</param>
    /// <param name="allowedPrefixes">Paths that may name the tokens: a folder (ending in a slash) allows every file below it, a file
    /// allows exactly that file</param>
    internal static IReadOnlyList<string> Find(string source, string relativePath, IEnumerable<string> tokens, IEnumerable<string> allowedPrefixes)
    {
        var normalized = relativePath.Replace('\\', '/');
        if (allowedPrefixes.Any(allowed => IsAllowed(normalized, allowed)))
        {
            return [];
        }

        return tokens.Where(token => source.Contains(token, StringComparison.Ordinal)).ToList();
    }

    private static bool IsAllowed(string path, string allowed) =>
        allowed.EndsWith('/') ? path.StartsWith(allowed, StringComparison.Ordinal) : string.Equals(path, allowed, StringComparison.Ordinal);

    internal static IReadOnlyList<string> ScanApi(IEnumerable<string> tokens, IEnumerable<string> allowedPrefixes) =>
        RepositoryPaths.ApiSourceFiles()
            .SelectMany(path => Find(File.ReadAllText(path), RepositoryPaths.Relative(path), tokens, allowedPrefixes)
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ToList();
}
