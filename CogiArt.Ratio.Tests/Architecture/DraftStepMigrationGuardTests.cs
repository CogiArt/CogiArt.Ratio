// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The table of the steps on Dictor's drafts holds exactly the listed columns, none of them a text of the owner, of the model or of a
/// draft, and it goes with the run.
/// </summary>
[TestFixture]
public class DraftStepMigrationGuardTests
{
    private const string Time = "timestamp with time zone";

    private static readonly string[] Columns =
    [
        "asked_utc " + Time, "at_utc " + Time, "conversation_id uuid", "kind character varying(20)", "made_rule boolean",
        "order_id uuid", "owner_id integer", "run_id uuid",
    ];

    [Test]
    public void The_table_holds_exactly_the_listed_columns_and_goes_with_the_run()
    {
        using var context = TestDatabase.CreateContext();
        var entity = context.Model.GetEntityTypes().Single(type => type.GetTableName() == DraftStepTables.Steps);

        entity.GetProperties().Select(property => $"{property.GetColumnName()} {property.GetColumnType()}").ShouldBe(Columns, ignoreOrder: true);
        entity.GetForeignKeys().ShouldHaveSingleItem().DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
    }
}
