// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The migration for the linked side of AppLink adds the column <c>llm_provider_setting.is_shared</c> and the table
/// <c>app_link_source</c>. The row version of a provider is PostgreSQL's system column <c>xmin</c>: it is in the model snapshot only,
/// no migration operation may add or drop it. The source scans of the other guards skip the <c>Migrations</c> folder.
/// </summary>
[TestFixture]
public class AppLinkMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string MigrationPattern = "*_AppLinkLinked.cs";
    private const string SnapshotFile = "RatioDbContextModelSnapshot.cs";
    private const string RowVersionColumn = "xmin";

    [Test]
    public void The_migration_adds_the_shared_flag_and_the_source_table_and_leaves_xmin_alone()
    {
        var source = File.ReadAllText(Directory
            .GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), MigrationPattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal)));

        source.ShouldContain("\"is_shared\"");
        source.ShouldContain("\"app_link_source\"");
        source.ShouldNotContain(RowVersionColumn);
    }

    [Test]
    public void The_model_snapshot_maps_the_row_version_to_xmin()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder, SnapshotFile));

        source.ShouldContain("\"" + RowVersionColumn + "\"");
    }
}
