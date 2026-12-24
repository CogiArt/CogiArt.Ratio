// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Stage 1 of the memory has no vector search: its migration creates the two memory tables and neither a <c>vector</c> column nor a
/// database extension, and the model snapshot names no vector type or extension either. The source scans of the other guards skip
/// the <c>Migrations</c> folder, so this guard reads the files itself.
/// The main context has no vector; the vector context has its own guard (<c>VectorMigrationGuardTests</c>).
/// </summary>
[TestFixture]
public class MemoryMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string MigrationPattern = "*_MemoryStage1.cs";
    private const string Stage2Pattern = "*_MemoryStage2.cs";
    private const string SuccessorPattern = "*_MemorySuccessor.cs";
    private const string SnapshotFile = "RatioDbContextModelSnapshot.cs";
    private static readonly string[] ForbiddenTokens = ["vector", "CREATE EXTENSION", "PostgresExtension"];

    [Test]
    public void The_stage_one_migration_creates_both_tables_without_vector_or_extension()
    {
        var source = File.ReadAllText(MigrationFile(MigrationPattern));

        source.ShouldContain("\"memory_items\"");
        source.ShouldContain("\"memory_candidates\"");
        ForbiddenTokens.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    [Test]
    public void The_stage_two_migration_adds_keywords_without_vector_or_extension()
    {
        var source = File.ReadAllText(MigrationFile(Stage2Pattern));

        source.ShouldContain("\"keywords\"");
        ForbiddenTokens.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    [Test]
    public void The_successor_migration_adds_one_column_without_vector_or_extension()
    {
        var source = File.ReadAllText(MigrationFile(SuccessorPattern));

        source.ShouldContain("\"superseded_by_id\"");
        ForbiddenTokens.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    [Test]
    public void The_model_snapshot_names_no_vector_type_or_extension()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder, SnapshotFile));

        ForbiddenTokens.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    private static string MigrationFile(string pattern) =>
        Directory.GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), pattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal));
}
