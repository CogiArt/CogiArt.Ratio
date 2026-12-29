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
        SourceTokenScan.ScanApi(["CallToolAsync", "PollJobAsync"], ["../common/", "Application/Orchestration/OrchestrationRunLoop.cs", OpenListReader]).ShouldBeEmpty();

    [Test]
    public void Only_the_service_of_the_conversations_and_the_reader_of_the_open_list_begin_a_run() =>
        SourceTokenScan.ScanApi(["BeginRun"], ["../common/", "Application/Orchestration/OrchestrationService.cs", OpenListReader]).ShouldBeEmpty();

    [Test]
    public void The_reader_of_the_open_list_names_exactly_its_three_reading_tools()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OpenListReader));

        Regex.Matches(source, @"catalog, [\w.!]+, (\w+\.\w+)").Select(match => match.Groups[1].Value)
            .ShouldBe(["DictorListProtocol.ListDrafts", "AuditusNoteProtocol.ListNotes", "AuditusNoteProtocol.GetNote"], ignoreOrder: true);
        Regex.Count(source, @"\b(Tool|Choose)\(").ShouldBe(6, "two definitions, two calls of Choose, one of Tool in it and one for get_note");
        Regex.Matches(source, @"CallToolAsync\(\s*(\w+)\.ToolKey").Select(match => match.Groups[1].Value)
            .ShouldBe(["list", "list", "single"]);
        Regex.Count(source, "CallToolAsync").ShouldBe(3);
        Regex.Count(source, @"(?m)^(?!\s*///).*?""[^""]*""").ShouldBe(1, "the log message is the only text; a tool is named by its constant");
        foreach (var forbidden in new[] { "ConfirmAsync", "PollJobAsync", "DictorJobProtocol", "GetDraft" })
        {
            source.ShouldNotContain(forbidden);
        }

        (DictorListProtocol.ListDrafts, AuditusNoteProtocol.ListNotes, AuditusNoteProtocol.GetNote).ShouldBe(("list_drafts", "list_notes", "get_note"));
    }

    [Test]
    public void The_one_run_that_begins_as_not_foreign_asks_dictor_once_with_constants_only()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OpenListReader)).ReplaceLineEndings("\n");
        var start = source.IndexOf("Task<SourceRead?> DictorAsync(", StringComparison.Ordinal);
        var body = source[start..source.IndexOf("\n    }\n", start, StringComparison.Ordinal)];

        body.ShouldStartWith("Task<SourceRead?> DictorAsync(McpClientToolDescriptor list, KnownAppConnections apps, CancellationToken cancellationToken)\n");
        body.ShouldContain(
            """
                    var arguments = new JsonObject
                    {
                        [DictorOrderStates.StateKey] = DictorOrderStates.AllValue,
                        [DictorOrderStates.LimitArgument] = OpenItemLimits.DictorOrders,
                    };
                    var result = await mcp.BeginRun(foreignContent: false).CallToolAsync(list.ToolKey, arguments, cancellationToken);
            """.ReplaceLineEndings("\n"));
        Regex.Count(body, @"\barguments\b").ShouldBe(2);
        Regex.Count(body, "CallToolAsync|BeginRun").ShouldBe(2);
        Regex.Count(source, @"DictorAsync\(dictor\.Tool!").ShouldBe(1);
        Regex.Count(source, "BeginRun").ShouldBe(2);
        Regex.Matches(source, @"BeginRun\(([^)]*)\)").Select(match => match.Groups[1].Value).ShouldBe(["foreignContent: false", "foreignContent: true"]);
    }
}
