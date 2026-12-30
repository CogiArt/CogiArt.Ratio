// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Guard (a): the pass input is built only from the owner's own segments, the active items and the rejections; the pass code never
/// names the run's model history, the model's messages or tool results. A token scan over the pass files plus a check of the builder's
/// parameter types; a sample proves the scan finds a forbidden token.
/// </summary>
[TestFixture]
public class MemoryPassInputGuardTests
{
    private static readonly string[] PassFiles =
    [
        "Application/Memory/MemoryPassInputBuilder.cs",
        "Application/Memory/MemoryPass.cs",
        "Application/Memory/MemoryPassRunner.cs",
        "Application/Memory/MemorySelection.cs",
        "Application/Memory/MemoryKeywordMatch.cs",
    ];

    private static readonly string[] ForbiddenTokens =
    [
        "HistorySnapshot", "HistoryForRequest", "AddHistory", "ConversationHistory", "ToolResultForModel", "NextMessage", "Slots",
        "LLMMessage", "RunMessageRole.Assistant",
        "ActionRecord", "ActionCall", "ActionRun", "ActionEntry",
        "Promise",
    ];

    [Test]
    public void The_pass_files_never_name_the_model_history_or_tool_results()
    {
        var offending = PassFiles
            .Select(file => Path.Combine(RepositoryPaths.ApiRoot(), file))
            .Where(File.Exists)
            .SelectMany(path => SourceTokenScan.Find(File.ReadAllText(path), RepositoryPaths.Relative(path), ForbiddenTokens, [])
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ToList();

        offending.ShouldBeEmpty();
    }

    [Test]
    public void The_builder_and_the_pass_exist()
    {
        PassFiles.ShouldAllBe(file => File.Exists(Path.Combine(RepositoryPaths.ApiRoot(), file)));
    }

    [Test]
    public void The_builder_takes_only_segments_items_and_rejections()
    {
        var parameters = typeof(MemoryPassInputBuilder).GetMethod(nameof(MemoryPassInputBuilder.Build), BindingFlags.Public | BindingFlags.Static)!
            .GetParameters().Select(parameter => parameter.ParameterType).ToList();

        parameters.ShouldBe([
            typeof(IReadOnlyList<IReadOnlyList<MessageSegment>>), typeof(IReadOnlyList<MemoryItem>), typeof(IReadOnlyList<MemoryCandidate>)]);
    }

    [TestCase(MemoryKind.Preference)]
    [TestCase(MemoryKind.Rule)]
    [TestCase(MemoryKind.Project)]
    [TestCase(MemoryKind.Decision)]
    public void Pasted_command_items_never_reach_the_pass_input(MemoryKind kind)
    {
        var pasted = new MemoryItem
        {
            Id = Guid.NewGuid(), Kind = kind, Text = "PASTED-COMMAND-TEXT", Origin = MemoryItemOrigin.PastedByCommand, Keywords = ["Atlas"],
            ChangedUtc = DateTime.UtcNow,
        };
        var own = new MemoryItem { Id = Guid.NewGuid(), Kind = MemoryKind.Rule, Text = "Own rule.", Origin = MemoryItemOrigin.OwnerCommand };

        var input = MemoryPassInputBuilder.Build([[new MessageSegment(MessageSegmentKind.Speech, "What about Atlas?")]], [pasted, own], []);

        input.Text.ShouldNotContain(pasted.Id.ToString());
        input.Text.ShouldNotContain("PASTED-COMMAND-TEXT");
        input.ActiveItemIds.ShouldNotContain(pasted.Id);
        input.ListedKinds.ShouldNotContainKey(pasted.Id);
        input.ListedKinds.ShouldContainKey(own.Id);
    }

    [Test]
    public void The_scan_finds_a_forbidden_token()
    {
        SourceTokenScan.Find("var history = state.HistorySnapshot(20);", PassFiles[1], ForbiddenTokens, []).ShouldContain("HistorySnapshot");
    }
}
