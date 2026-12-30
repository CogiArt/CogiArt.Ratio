// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The three tables of the supposed habits hold exactly the listed columns, so no column for a message can come in unseen; the migration
/// only makes new tables, ties the evidence to its run and its habit with a cascade and drops a waiting habit with too little of it.
/// </summary>
[TestFixture]
public class HabitMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string Pattern = "*_Habits.cs";
    private const string Time = "timestamp with time zone";
    private const string Cascade = "onDelete: ReferentialAction.Cascade";
    private const string Trigger = "AFTER DELETE ON memory_habit_evidence";
    private const string UpStart = "void Up(";
    private const string DownStart = "void Down(";
    private static readonly string[] Changing = ["AddColumn", "AlterColumn", "DropColumn", "DropTable", "RenameColumn"];

    private static readonly string[] Columns =
    [
        "memory_habit_evidence.conversation_id uuid", "memory_habit_evidence.habit_id uuid", "memory_habit_evidence.run_id uuid",
        "memory_habit_switches.last_completed_utc " + Time, "memory_habit_switches.last_left_out integer",
        "memory_habit_switches.last_messages integer", "memory_habit_switches.last_named integer",
        "memory_habit_switches.last_not_kept integer", "memory_habit_switches.last_round_utc " + Time,
        "memory_habit_switches.owner_created_utc " + Time, "memory_habit_switches.owner_id integer",
        "memory_habit_switches.since_utc " + Time, "memory_habit_switches.stopped_utc " + Time,
        "memory_habit_switches.wrong_answers boolean[]",
        "memory_habits.declined_utc " + Time, "memory_habits.found_utc " + Time, "memory_habits.id uuid",
        "memory_habits.keywords text[]", "memory_habits.kind character varying(20)", "memory_habits.missed integer",
        "memory_habits.owner_id integer", "memory_habits.sentence character varying(300)",
        "memory_habits.shown_sentence character varying(300)", "memory_habits.shown_utc " + Time,
        "memory_habits.state character varying(20)",
    ];

    [Test]
    public void The_three_tables_hold_exactly_the_listed_columns()
    {
        using var context = TestDatabase.CreateContext();
        var tables = new[] { HabitTables.Habits, HabitTables.Evidence, HabitTables.Switches };

        var actual = context.Model.GetEntityTypes()
            .Where(entity => tables.Contains(entity.GetTableName(), StringComparer.Ordinal))
            .SelectMany(entity => entity.GetProperties()
                .Select(property => $"{entity.GetTableName()}.{property.GetColumnName()} {property.GetColumnType()}"));

        actual.ShouldBe(Columns, ignoreOrder: true);
    }

    [Test]
    public void The_migration_only_makes_new_tables_and_drops_by_trigger()
    {
        var source = File.ReadAllText(Directory.GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), Pattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal)));
        var up = source[source.IndexOf(UpStart, StringComparison.Ordinal)..source.IndexOf(DownStart, StringComparison.Ordinal)];

        Changing.Where(token => up.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        up.Split(Cascade).Length.ShouldBe(3);
        up.ShouldContain(Trigger);
    }
}
