// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The four tables of the weekly reading hold exactly the listed columns, so no column for a message can come in unseen; the migration
/// ties the evidence to its run with a cascade, drops a waiting guess without evidence by trigger and needs no <c>vector</c>.
/// </summary>
[TestFixture]
public class ReadingMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string Pattern = "*_LongTurnQuestion.cs";
    private const string Time = "timestamp with time zone";
    private static readonly string[] Required =
    [
        "principalTable: \"conversation_runs\"", "ReferentialAction.Cascade", "AFTER DELETE ON memory_guess_evidence",
    ];
    private static readonly string[] Forbidden = ["vector", "CREATE EXTENSION", "PostgresExtension"];

    private static readonly string[] Columns =
    [
        "memory_guess_evidence.conversation_id uuid", "memory_guess_evidence.guess_id uuid", "memory_guess_evidence.run_id uuid",
        "memory_guesses.declined_utc " + Time, "memory_guesses.found_utc " + Time, "memory_guesses.id uuid",
        "memory_guesses.kind character varying(20)", "memory_guesses.matter character varying(200)", "memory_guesses.owner_id integer",
        "memory_guesses.shown_utc " + Time, "memory_guesses.state character varying(20)", "memory_guesses.turn character varying(20)",
        "memory_long_turn_switches.long_turns_since_utc " + Time, "memory_long_turn_switches.owner_created_utc " + Time,
        "memory_long_turn_switches.owner_id integer", "memory_long_turn_switches.released_utc " + Time + "[]",
        "memory_readings.blocked_against integer", "memory_readings.blocked_same integer", "memory_readings.blocked_subject integer",
        "memory_readings.blocked_unclear integer", "memory_readings.calls integer", "memory_readings.characters integer",
        "memory_readings.discarded_invalid integer", "memory_readings.evidence_gone integer", "memory_readings.id uuid",
        "memory_readings.input_tokens integer", "memory_readings.left_out_by_limit integer", "memory_readings.messages integer",
        "memory_readings.named integer", "memory_readings.outcome character varying(20)", "memory_readings.output_tokens integer",
        "memory_readings.over_candidate_limit integer", "memory_readings.owner_id integer", "memory_readings.seconds integer",
        "memory_readings.started_utc " + Time, "memory_readings.stored integer",
    ];

    [Test]
    public void The_four_tables_hold_exactly_the_listed_columns()
    {
        using var context = TestDatabase.CreateContext();

        Differences(ColumnsOf(context.Model), Columns).ShouldBeEmpty();
    }

    [Test]
    public void The_comparison_finds_a_column_for_a_message() =>
        Differences(Columns.Append("memory_guesses.message text"), Columns).ShouldBe(["memory_guesses.message text"]);

    [Test]
    public void The_migration_cascades_and_drops_by_trigger()
    {
        var source = File.ReadAllText(Directory.GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), Pattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal)));

        Required.Where(token => !source.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        Forbidden.Where(token => source.Contains(token, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
    }

    private static IEnumerable<string> ColumnsOf(IModel model)
    {
        var tables = new[] { ReadingTables.Guesses, ReadingTables.Evidence, ReadingTables.Readings, ReadingTables.LongTurnSwitches };
        return model.GetEntityTypes()
            .Where(entity => tables.Contains(entity.GetTableName(), StringComparer.Ordinal))
            .SelectMany(entity => entity.GetProperties()
                .Select(property => $"{entity.GetTableName()}.{property.GetColumnName()} {property.GetColumnType()}"));
    }

    private static IEnumerable<string> Differences(IEnumerable<string> actual, IEnumerable<string> expected)
    {
        var (left, right) = (actual.ToHashSet(StringComparer.Ordinal), expected.ToList());
        return left.Except(right).Concat(right.Except(left)).Order(StringComparer.Ordinal).ToList();
    }
}
