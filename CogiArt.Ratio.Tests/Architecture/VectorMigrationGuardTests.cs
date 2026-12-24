// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The vector context has its own migrations folder: it creates exactly the listed tables, each with one vector column of the model's
/// dimension. No source file of the API, migrations included, creates or updates a database extension; only the installation does.
/// </summary>
[TestFixture]
public class VectorMigrationGuardTests
{
    private const string VectorMigrationsFolder = "Infrastructure/Persistence/Migrations/Vectors";
    private const string DesignerSuffix = ".Designer.cs";
    private const string SnapshotSuffix = "ModelSnapshot.cs";
    private static readonly string[] Tables = [MemoryVectorTables.Embeddings];
    private static readonly string[] ForbiddenTokens = ["CREATE EXTENSION", "ALTER EXTENSION", "HasPostgresExtension", "PostgresExtension"];

    [Test]
    public void The_vector_migrations_create_exactly_the_listed_tables_each_with_one_vector_column_of_the_model_dimension()
    {
        var source = string.Concat(Directory
            .GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), VectorMigrationsFolder), "*.cs")
            .Where(path => !path.EndsWith(DesignerSuffix, StringComparison.Ordinal) && !path.EndsWith(SnapshotSuffix, StringComparison.Ordinal))
            .Select(File.ReadAllText));

        var created = Regex.Matches(source, @"CREATE TABLE\s+(\w+)", RegexOptions.IgnoreCase).Select(match => match.Groups[1].Value).ToList();
        var dimensions = Regex.Matches(source, @"\bvector\((\d+)\)", RegexOptions.IgnoreCase).Select(match => int.Parse(match.Groups[1].Value)).ToList();

        created.ShouldBe(Tables);
        source.ShouldNotContain("CreateTable(");
        dimensions.ShouldBe(Enumerable.Repeat(MemoryEmbeddingLimits.Dimension, Tables.Length).ToList());
    }

    [Test]
    public void No_source_file_of_the_api_creates_or_updates_a_database_extension()
    {
        var offenders = Directory.EnumerateFiles(RepositoryPaths.ApiRoot(), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(segment => segment is "bin" or "obj"))
            .Where(path => ForbiddenTokens.Any(token => File.ReadAllText(path).Contains(token, StringComparison.OrdinalIgnoreCase)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
