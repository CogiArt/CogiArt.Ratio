// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Guard of the keyword selection (design 7.3, ND 6): the selection takes only items, owner messages and a cap, reads only speech segments, and has exactly two callers.
/// </summary>
[TestFixture]
public class MemorySelectionGuardTests
{
    private const string SelectionFile = "Application/Memory/MemorySelection.cs";
    private const string BuilderFile = "Application/Memory/MemoryPassInputBuilder.cs";
    private const string RunLoopFile = "Application/Orchestration/OrchestrationRunLoop.cs";
    private const string SelectCall = "MemorySelection.Select(";
    private const string OwnerMessagesPattern = @"^(?:\w+\.)*ConversationOwnerMessages\(state\)$";
    private const string SelectSecondArgumentPattern = @"MemorySelection\.Select\(\s*[^,]+,\s*([^,]+?)\s*,";
    private const string IdentifierPattern = @"^\w+$";
    private const string AssignmentPatternFormat = @"\b{0}\s*=\s*([^;]+);";
    private const string SampleFromOwnerMessages = "var m = runs.ConversationOwnerMessages(state); MemorySelection.Select(items, m, 6);";
    private const string SampleDirect = "MemorySelection.Select(items, runs.ConversationOwnerMessages(state), 6);";
    private const string SampleFromOtherSource = "var m = history.Messages; MemorySelection.Select(items, m, 6);";
    private const string SampleMixedAssignments = "var m = runs.ConversationOwnerMessages(state); m = other; MemorySelection.Select(items, m, 6);";
    private const string SampleOtherArgument = "MemorySelection.Select(items, other, 6); var x = runs.ConversationOwnerMessages(state);";

    private static readonly string[] ForbiddenTokens =
    [
        "MessageSegmentKind.Pasted", "MessageSegmentKind.Unclassified", "ToolResultForModel", "LLMMessage", "RunMessageRole.Assistant",
    ];

    private static string Source(string relative) => File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), relative));

    [Test]
    public void Select_takes_only_items_owner_messages_and_a_cap()
    {
        var parameters = typeof(MemorySelection).GetMethod(nameof(MemorySelection.Select), BindingFlags.Public | BindingFlags.Static)!
            .GetParameters().Select(parameter => parameter.ParameterType).ToList();

        parameters.ShouldBe([typeof(IReadOnlyList<MemoryItem>), typeof(IReadOnlyList<IReadOnlyList<MessageSegment>>), typeof(int)]);
    }

    [Test]
    public void The_selection_reads_speech_and_never_foreign_text()
    {
        var source = Source(SelectionFile);

        source.ShouldContain("MessageSegmentKind.Speech");
        SourceTokenScan.Find(source, SelectionFile, ForbiddenTokens, []).ShouldBeEmpty();
    }

    [Test]
    public void The_pasted_hint_can_only_return_a_flag()
    {
        typeof(MemoryPastedHint).GetMethod(nameof(MemoryPastedHint.AnySkipped), BindingFlags.Public | BindingFlags.Static)!.ReturnType.ShouldBe(typeof(bool));
    }

    [Test]
    public void Only_the_builder_and_the_run_loop_call_the_selection()
    {
        SourceTokenScan.ScanApi([SelectCall], [BuilderFile, RunLoopFile, SelectionFile]).ShouldBeEmpty();
    }

    [Test]
    public void The_builder_calls_the_selection()
    {
        Source(BuilderFile).ShouldContain(SelectCall);
    }

    [Test]
    public void The_run_loop_calls_the_selection()
    {
        Source(RunLoopFile).ShouldContain(SelectCall);
    }

    [Test]
    public void The_run_loop_passes_the_conversations_owner_messages()
    {
        PassesOwnerMessages(Source(RunLoopFile)).ShouldBeTrue();
    }

    [TestCase(SampleDirect, true)]
    [TestCase(SampleFromOwnerMessages, true)]
    [TestCase(SampleFromOtherSource, false)]
    [TestCase(SampleMixedAssignments, false)]
    [TestCase(SampleOtherArgument, false)]
    public void The_owner_messages_rule_accepts_only_the_conversation_owner_messages(string source, bool expected)
    {
        PassesOwnerMessages(source).ShouldBe(expected);
    }

    private static bool PassesOwnerMessages(string source)
    {
        var call = Regex.Match(source, SelectSecondArgumentPattern);
        if (!call.Success)
        {
            return false;
        }

        var argument = call.Groups[1].Value.Trim();
        if (Regex.IsMatch(argument, OwnerMessagesPattern))
        {
            return true;
        }

        if (!Regex.IsMatch(argument, IdentifierPattern))
        {
            return false;
        }

        var assignments = Regex.Matches(source, string.Format(AssignmentPatternFormat, Regex.Escape(argument)));
        return assignments.Count > 0 && assignments.All(assignment => Regex.IsMatch(assignment.Groups[1].Value.Trim(), OwnerMessagesPattern));
    }

    [Test]
    public void The_scan_finds_a_pasted_segment_token()
    {
        SourceTokenScan.Find("var x = MessageSegmentKind.Pasted;", SelectionFile, ForbiddenTokens, []).ShouldContain("MessageSegmentKind.Pasted");
    }
}
