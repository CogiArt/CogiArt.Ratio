// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The three tables of the promises hold exactly the listed columns, so no column for a message or a quote's words can come in unseen;
/// the first migration only makes new tables and ties lines and reading marks to their run with a cascade, the later ones add columns.
/// </summary>
[TestFixture]
public class PromiseMigrationGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string Pattern = "*_Promises.cs";
    private const string UnansweredPattern = "*_PromiseUnanswered.cs";
    private const string OffersPattern = "*_PromiseOffers.cs";
    private const string Operation = "migrationBuilder.";
    private const string Time = "timestamp with time zone";
    private const string Cascade = "onDelete: ReferentialAction.Cascade";
    private const string UpStart = "void Up(";
    private const string DownStart = "void Down(";
    private static readonly string[] Changing = ["AddColumn", "AlterColumn", "DropColumn", "DropTable", "RenameColumn", ".Sql("];

    private static readonly string[] UnansweredParts =
        ["AddColumn<int>(", "name: \"last_unanswered\"", "table: \"promise_switches\"", "nullable: false", "defaultValue: 0)"];

    private static readonly string[] Columns =
    [
        "promise_messages.last_tried_utc " + Time, "promise_messages.owner_id integer", "promise_messages.read boolean",
        "promise_messages.run_id uuid", "promise_messages.tries integer",
        "promise_switches.counter_since_utc " + Time, "promise_switches.last_left integer", "promise_switches.last_not_kept integer",
        "promise_switches.last_round_utc " + Time, "promise_switches.owner_created_utc " + Time, "promise_switches.owner_id integer",
        "promise_switches.since_utc " + Time, "promise_switches.stopped_by_counter_utc " + Time, "promise_switches.last_unanswered integer",
        "promises.due_on date", "promises.end character varying(20)", "promises.ended_utc " + Time, "promises.found_utc " + Time,
        "promises.id uuid", "promises.kept_utc " + Time, "promises.matter character varying(200)", "promises.owner_id integer",
        "promises.quote_length integer", "promises.quote_start integer", "promises.run_id uuid", "promises.said_utc " + Time,
        "promises.offered_utc " + Time, "promises.offer_answer character varying(3)", "promises.offer_answered_utc " + Time,
        "promise_switches.offer_since_utc " + Time, "promise_switches.offer_stopped_by_counter_utc " + Time,
        "promise_switches.offer_counter_since_utc " + Time, "promise_switches.last_offer_utc " + Time,
        "promise_switches.last_offer_promise_id uuid", "promise_switches.helped_by_offer integer",
        "promise_switches.helped_by_button integer",
    ];

    [Test]
    public void The_migration_of_the_offers_only_adds_columns_that_older_code_can_leave_out()
    {
        var up = UpOf(OffersPattern);
        var operations = up.Split(Operation).Skip(1).ToList();

        operations.Count.ShouldBe(10);
        operations.ShouldAllBe(operation => operation.StartsWith("AddColumn<", StringComparison.Ordinal)
            && (operation.Contains("nullable: true", StringComparison.Ordinal) || operation.Contains("defaultValue: 0", StringComparison.Ordinal)));
    }

    [Test]
    public void The_three_tables_hold_exactly_the_listed_columns()
    {
        using var context = TestDatabase.CreateContext();
        var tables = new[] { PromiseTables.Promises, PromiseTables.Messages, PromiseTables.Switches };

        var actual = context.Model.GetEntityTypes()
            .Where(entity => tables.Contains(entity.GetTableName(), StringComparer.Ordinal))
            .SelectMany(entity => entity.GetProperties()
                .Select(property => $"{entity.GetTableName()}.{property.GetColumnName()} {property.GetColumnType()}"));

        actual.ShouldBe(Columns, ignoreOrder: true);
    }

    [Test]
    public void The_migration_only_makes_new_tables_and_cascades_from_the_run()
    {
        var up = UpOf(Pattern);

        Changing.Where(token => up.Contains(token, StringComparison.Ordinal)).ShouldBeEmpty();
        up.Split(Cascade).Length.ShouldBe(3);
    }

    [Test]
    public void The_later_migration_only_adds_the_one_counter_with_default_zero()
    {
        var up = UpOf(UnansweredPattern);

        up.Split(Operation).Length.ShouldBe(2);
        UnansweredParts.Where(part => !up.Contains(part, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    private static string UpOf(string pattern)
    {
        var source = File.ReadAllText(Directory.GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), pattern)
            .Single(path => !path.EndsWith(".Designer.cs", StringComparison.Ordinal)));
        return source[source.IndexOf(UpStart, StringComparison.Ordinal)..source.IndexOf(DownStart, StringComparison.Ordinal)];
    }
}
