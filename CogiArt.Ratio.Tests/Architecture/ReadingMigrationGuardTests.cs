// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The migration of the weekly reading creates its four tables, ties the evidence to its run with a cascade and drops a waiting guess
/// without evidence by trigger; it has no column for a message, no <c>vector</c> and no extension.
/// </summary>
[TestFixture]
public class ReadingMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string Pattern = "*_LongTurnQuestion.cs";
    private static readonly string[] Required =
    [
        "\"memory_guesses\"", "\"memory_guess_evidence\"", "\"memory_readings\"", "\"memory_long_turn_switches\"",
        "principalTable: \"conversation_runs\"", "ReferentialAction.Cascade", "AFTER DELETE ON memory_guess_evidence",
    ];
    private static readonly string[] Forbidden = ["vector", "CREATE EXTENSION", "PostgresExtension", "quote", "\"message\"", "origin_"];

    [Test]
    public void The_migration_creates_the_tables_without_a_copy_of_a_message()
    {
        var source = File.ReadAllText(Directory.GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), Pattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal)));

        Required.Where(token => !source.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        Forbidden.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }
}
