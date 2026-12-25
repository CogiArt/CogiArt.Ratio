// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// On a server the meaning search needs pgvector: app.conf names the extension, which only the server scripts create, and the
/// package that brings it for the PostgreSQL major the servers run.
/// </summary>
[TestFixture]
public class ServerVectorsGuardTests
{
    private const string Package = "postgresql-19-pgvector";

    [Test]
    public void The_server_gets_the_vector_extension_and_its_package()
    {
        var lines = File.ReadAllLines(Path.Combine(RepositoryPaths.RepositoryRoot(), "deploy", "app.conf"));

        Words(lines, "DB_EXTENSIONS").ShouldBe(["vector"]);
        Words(lines, "APT_PACKAGES").ShouldContain(Package);
    }

    private static string[] Words(string[] lines, string key) =>
        lines.Where(line => line.StartsWith(key + "=", StringComparison.Ordinal))
            .SelectMany(line => line[(key.Length + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
}
