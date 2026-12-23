// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The migration of the raise to CogiArt.Common R1 only adds: the table <c>app_link_shared_section</c> and the nullable column
/// <c>speech_setting.speech_pause_ms</c>. So the version before it still starts and works on the migrated database.
/// </summary>
[TestFixture]
public class CommonR1MigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string MigrationPattern = "*_CommonR1.cs";
    private const string DesignerSuffix = ".Designer.cs";
    private const string UpStart = "void Up(";
    private const string DownStart = "void Down(";
    private const string OperationPattern = @"migrationBuilder\.(\w+)";
    private const string PauseColumnPattern = @"migrationBuilder\.AddColumn<int>\(\s*name: ""speech_pause_ms""[^;]*;";

    [Test]
    public void The_migration_only_adds_the_shared_section_table_and_the_nullable_speech_pause()
    {
        var source = File.ReadAllText(Directory
            .GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), MigrationPattern)
            .Single(path => !path.EndsWith(DesignerSuffix, StringComparison.Ordinal)));
        var up = source[source.IndexOf(UpStart, StringComparison.Ordinal)..source.IndexOf(DownStart, StringComparison.Ordinal)];

        Regex.Matches(up, OperationPattern).Select(match => match.Groups[1].Value)
            .ShouldBe(["AddColumn", "CreateTable"], ignoreOrder: true);
        up.ShouldContain("\"app_link_shared_section\"");
        Regex.Match(up, PauseColumnPattern).Value.ShouldContain("nullable: true");
    }
}
