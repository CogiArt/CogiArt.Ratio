// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Ratio's own code calls a tool of another app only from the run loop, where the click rule for Visus stands before the call, and from the
/// one reader of the list "Still open", which may call exactly three reading tools and can confirm nothing.
/// </summary>
[TestFixture]
public class ToolCallPathGuardTests
{
    private const string OpenListReader = "Application/OpenItems/OpenItemReader.cs";

    [Test]
    public void Only_the_run_loop_and_the_reader_of_the_open_list_call_a_tool() =>
        SourceTokenScan.ScanApi(["CallToolAsync"], ["../common/", "Application/Orchestration/OrchestrationRunLoop.cs", OpenListReader]).ShouldBeEmpty();

    [Test]
    public void The_reader_of_the_open_list_names_exactly_its_three_reading_tools()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OpenListReader));

        Regex.Matches(source, @"Choose\(stored, apps, catalog, RatioKnownApps\.\w+, (\w+\.\w+)\)|, (AuditusNoteProtocol\.Get\w+)\)")
            .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
            .ShouldBe(["DictorListProtocol.ListDrafts", "AuditusNoteProtocol.ListNotes", "AuditusNoteProtocol.GetNote"], ignoreOrder: true);
        Regex.Matches(source, @"CallToolAsync\(\s*(\w+)\.ToolKey").Select(match => match.Groups[1].Value)
            .ShouldBe(["list", "list", "single"]);
        Regex.Count(source, "CallToolAsync").ShouldBe(3);
        foreach (var forbidden in new[] { "ConfirmAsync", "GetDraft", "CreateDraft", "ReviseDraft", "GetWritingResult", "PollAsync" })
        {
            source.ShouldNotContain(forbidden);
        }

        (DictorListProtocol.ListDrafts, AuditusNoteProtocol.ListNotes, AuditusNoteProtocol.GetNote).ShouldBe(("list_drafts", "list_notes", "get_note"));
    }
}
