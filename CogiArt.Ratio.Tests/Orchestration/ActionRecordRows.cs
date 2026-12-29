// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>The rows of the record of actions as the test database holds them; only tests read them.</summary>
internal static class ActionRecordRows
{
    internal static async Task<List<ActionRun>> RunsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<ActionRun>().AsNoTracking().OrderBy(row => row.StartedUtc).ToListAsync();
    }

    internal static async Task<List<ActionCall>> CallsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<ActionCall>().AsNoTracking().OrderBy(row => row.CalledUtc).ThenBy(row => row.Ordinal).ToListAsync();
    }

    internal static async Task<List<ActionCallArgument>> ArgumentsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<ActionCallArgument>().AsNoTracking().OrderBy(row => row.Position).ToListAsync();
    }

    /// <summary>Every column of every row of the three tables as one text.</summary>
    internal static async Task<string> DumpAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var rows = new List<string>();
        foreach (var table in new[] { ActionRecordTables.Runs, ActionRecordTables.Calls, ActionRecordTables.Arguments })
        {
            rows.AddRange(await context.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync());
        }

        return string.Join("\n", rows);
    }
}
