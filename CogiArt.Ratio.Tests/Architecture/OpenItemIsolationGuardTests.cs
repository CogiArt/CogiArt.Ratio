// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.OpenItems;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The list "Still open" is for the owner's eyes: no prompt, run or memory pass names it, its own code names no model, and its table
/// has no column that could hold a text of another app. The stored numbers are pinned.
/// </summary>
[TestFixture]
public class OpenItemIsolationGuardTests
{
    private static readonly string[] Home =
    [
        "Application/OpenItems/", "Domain/OpenItems/", "Infrastructure/Persistence/OpenItems/", "Presentation/Endpoints/OpenItem",
        "Presentation/Constants/OpenItemRoutes.cs", "Domain/Constants/OpenItem", "Infrastructure/Persistence/RatioDbContext.cs", "Program.cs",
    ];

    private static readonly string[] ModelNames =
        ["Llm", "LLM", "Prompt", "OrchestrationRun", "OrchestrationService", "RunStore", "HistorySnapshot", "AddHistory", "MemoryPass", "MemoryItem", "ConversationRun"];

    [Test]
    public void Nothing_outside_the_list_names_it()
    {
        var naming = new Regex(@"OpenItem|open_items|AuditusNoteProtocol|AuditusNotes\b|SourceRead\b|SourceEntry");
        string[] own = [.. Home, "Domain/Constants/AuditusNoteProtocol.cs"];

        RepositoryPaths.OwnApiSourceFiles().Select(RepositoryPaths.Relative)
            .Where(path => !own.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal)))
            .Where(path => naming.IsMatch(Source(path)))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_list_names_no_model_no_run_and_no_memory()
    {
        var files = RepositoryPaths.OwnApiSourceFiles().Select(RepositoryPaths.Relative)
            .Where(path => path.StartsWith("Application/OpenItems/", StringComparison.Ordinal)
                || path.StartsWith("Infrastructure/Persistence/OpenItems/", StringComparison.Ordinal)
                || path.StartsWith("Presentation/Endpoints/OpenItem", StringComparison.Ordinal))
            .ToList();

        files.Count.ShouldBeGreaterThan(10);
        files.SelectMany(path => ModelNames.Where(name => Source(path).Contains(name, StringComparison.Ordinal)).Select(name => $"{path}: {name}"))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_table_holds_ids_numbers_and_times_only()
    {
        using var context = TestDatabase.CreateContext();

        context.Model.FindEntityType(typeof(OpenItem))!.GetProperties().Select(property => $"{property.GetColumnName()} {property.GetColumnType()}")
            .ShouldBe(
            [
                "id uuid", "owner_id integer", "source integer", "external_id uuid", "created_utc timestamp with time zone", "due_on date",
                "last_open_utc timestamp with time zone", "expires_utc timestamp with time zone", "end integer",
                "ended_utc timestamp with time zone",
            ], ignoreOrder: true);
    }

    [Test]
    public void The_stored_numbers_do_not_move()
    {
        Enum.GetValues<OpenItemSource>().Select(value => $"{value}={(int)value}").ShouldBe(["Dictor=0", "Auditus=1"]);
        Enum.GetValues<OpenItemEnd>().Select(value => $"{value}={(int)value}")
            .ShouldBe(["ReadDone=0", "DoneByOwner=1", "NotNeeded=2", "Expired=3"]);
    }

    private static string Source(string relative) => File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), relative));
}
