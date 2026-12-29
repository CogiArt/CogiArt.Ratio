// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Guard of the keyword selection (design 7.3, ND 6): the selection takes only items, owner messages and a cap, reads only speech segments, and has exactly two callers.
/// </summary>
[TestFixture]
public class MemorySelectionGuardTests
{
    private const string SelectionFile = "Application/Memory/MemorySelection.cs";
    private const string BuilderFile = "Application/Memory/MemoryPassInputBuilder.cs";
    private const string RunLoopFile = "Application/Orchestration/OrchestrationRunLoop.cs";
    private const string PassRunnerFile = "Application/Memory/MemoryPassRunner.cs";
    private const string SelectCall = "MemorySelection.Select(";
    private const string OwnerMessagesPattern = @"^(?:\w+\.)*ConversationOwnerMessages\(state\)$";
    private const string PassRequestCall = "new MemoryPassRequest(";
    private const int SelectArgumentIndex = 1;
    private const string QueryFile = "Application/Memory/MemoryMeaningQuery.cs";
    private const string RecallFile = "Application/Memory/MemoryMeaningRecall.cs";
    private const string SearchCall = "search.FindAsync(";
    private const string SentenceFile = "Application/Memory/MemorySearchSentence.cs";
    private const string SentenceInputCall = "sentences.Input(";
    private const string SentenceAskCall = "sentences.AskAsync(";
    private const string SentenceResultPattern = @"\bmade\b";
    private const string SearchQuestionPattern = @"\bquestion\b";
    private const string RecallCall = "recall.FindAsync(";
    private const int RecallArgumentIndex = 1;
    private const int PassRequestArgumentIndex = 2;
    private const string IndirectWritePatternFormat = @"\b{0}\s*\?\?=|\b(?:out|ref)\s+(?:var\s+)?{0}\b|\((?:[^()]*,\s*)?{0}(?:\s*,[^()]*)?\)\s*=(?!=)";
    private const string IdentifierPattern = @"^\w+$";
    private const string AssignmentPatternFormat = @"\b{0}\s*=\s*([^;]+);";
    private const string SampleFromOwnerMessages = "var m = runs.ConversationOwnerMessages(state); MemorySelection.Select(items, m, 6);";
    private const string SampleDirect = "MemorySelection.Select(items, runs.ConversationOwnerMessages(state), 6);";
    private const string SampleFromOtherSource = "var m = history.Messages; MemorySelection.Select(items, m, 6);";
    private const string SampleMixedAssignments = "var m = runs.ConversationOwnerMessages(state); m = other; MemorySelection.Select(items, m, 6);";
    private const string SampleSecondCallOther = "MemorySelection.Select(items, runs.ConversationOwnerMessages(state), 6); MemorySelection.Select(items, other, 6);";
    private const string SampleTwoGoodCalls = "MemorySelection.Select(items, runs.ConversationOwnerMessages(state), 6); MemorySelection.Select(items, runs.ConversationOwnerMessages(state), 3);";
    private const string SampleNullCoalescing = "var m = runs.ConversationOwnerMessages(state); m ??= other; MemorySelection.Select(items, m, 6);";
    private const string SampleOutArgument = "var m = runs.ConversationOwnerMessages(state); Fill(out m); MemorySelection.Select(items, m, 6);";
    private const string SampleRefArgument = "var m = runs.ConversationOwnerMessages(state); Fill(ref m); MemorySelection.Select(items, m, 6);";
    private const string SampleDeconstruction = "var m = runs.ConversationOwnerMessages(state); (a, m) = (1, other); MemorySelection.Select(items, m, 6);";
    private const string SampleDeconstructionDeclared = "var (a, m) = (1, other); MemorySelection.Select(items, m, 6);";
    private const string SampleRequestDirect = "var request = new MemoryPassRequest(state.OwnerId, state.ConversationId, runs.ConversationOwnerMessages(state));";
    private const string SampleRequestFromVariable = "var m = runs.ConversationOwnerMessages(state); var request = new MemoryPassRequest(state.OwnerId, state.ConversationId, m);";
    private const string SampleRequestOther = "var request = new MemoryPassRequest(state.OwnerId, state.ConversationId, history.Messages);";
    private const string SampleRequestMixed = "var m = runs.ConversationOwnerMessages(state); m = other; var request = new MemoryPassRequest(state.OwnerId, state.ConversationId, m);";
    private const string SampleOtherArgument = "MemorySelection.Select(items, other, 6); var x = runs.ConversationOwnerMessages(state);";

    private static readonly string[] ForbiddenTokens =
    [
        "MessageSegmentKind.Pasted", "MessageSegmentKind.Unclassified", "ToolResultForModel", "LLMMessage", "RunMessageRole.Assistant",
        "ActionRecord", "ActionCall", "ActionRun", "ActionEntry",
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
    [TestCase(SampleSecondCallOther, false)]
    [TestCase(SampleTwoGoodCalls, true)]
    [TestCase(SampleNullCoalescing, false)]
    [TestCase(SampleOutArgument, false)]
    [TestCase(SampleRefArgument, false)]
    [TestCase(SampleDeconstruction, false)]
    [TestCase(SampleDeconstructionDeclared, false)]
    public void The_owner_messages_rule_accepts_only_the_conversation_owner_messages(string source, bool expected)
    {
        PassesOwnerMessages(source).ShouldBe(expected);
    }

    [Test]
    public void The_pass_runner_passes_the_conversations_owner_messages()
    {
        PassRequestUsesOwnerMessages(Source(PassRunnerFile)).ShouldBeTrue();
    }

    [TestCase(SampleRequestDirect, true)]
    [TestCase(SampleRequestFromVariable, true)]
    [TestCase(SampleRequestOther, false)]
    [TestCase(SampleRequestMixed, false)]
    public void The_pass_request_rule_accepts_only_the_conversation_owner_messages(string source, bool expected)
    {
        PassRequestUsesOwnerMessages(source).ShouldBe(expected);
    }

    private static bool PassRequestUsesOwnerMessages(string source) => ArgumentIsOwnerMessages(source, PassRequestCall, PassRequestArgumentIndex);

    private static bool PassesOwnerMessages(string source) => ArgumentIsOwnerMessages(source, SelectCall, SelectArgumentIndex);

    private static bool ArgumentIsOwnerMessages(string source, string callToken, int argumentIndex)
    {
        var arguments = CallArguments(source, callToken, argumentIndex);
        return arguments.Count > 0 && arguments.All(argument => IsOwnerMessages(source, argument));
    }

    private static bool IsOwnerMessages(string source, string argument)
    {
        if (Regex.IsMatch(argument, OwnerMessagesPattern))
        {
            return true;
        }

        if (!Regex.IsMatch(argument, IdentifierPattern))
        {
            return false;
        }

        var name = Regex.Escape(argument);
        if (Regex.IsMatch(source, string.Format(IndirectWritePatternFormat, name)))
        {
            return false;
        }

        var assignments = Regex.Matches(source, string.Format(AssignmentPatternFormat, name));
        return assignments.Count > 0 && assignments.All(assignment => Regex.IsMatch(assignment.Groups[1].Value.Trim(), OwnerMessagesPattern));
    }

    private static List<string> CallArguments(string source, string callToken, int argumentIndex)
    {
        var found = new List<string>();
        var from = 0;
        while (source.IndexOf(callToken, from, StringComparison.Ordinal) is var at && at >= 0)
        {
            var arguments = new List<string>();
            var current = new StringBuilder();
            var depth = 1;
            var position = at + callToken.Length;
            for (; position < source.Length && depth > 0; position++)
            {
                var character = source[position];
                depth += character is '(' or '[' or '{' ? 1 : character is ')' or ']' or '}' ? -1 : 0;
                if (depth == 1 && character == ',')
                {
                    arguments.Add(current.ToString().Trim());
                    current.Clear();
                }
                else if (depth > 0)
                {
                    current.Append(character);
                }
            }

            arguments.Add(current.ToString().Trim());
            found.Add(argumentIndex < arguments.Count ? arguments[argumentIndex] : string.Empty);
            from = position;
        }

        return found;
    }

    [Test]
    public void The_meaning_question_reads_speech_and_never_foreign_text()
    {
        var source = Source(QueryFile);

        source.ShouldContain("MessageSegmentKind.Speech");
        SourceTokenScan.Find(source, QueryFile, ForbiddenTokens, []).ShouldBeEmpty();
    }

    [Test]
    public void Only_speech_enters_both_queries()
    {
        var (newest, withPrevious) = MemoryMeaningQuery.Of(
            [[Segment(MessageSegmentKind.Speech, "before"), Segment(MessageSegmentKind.Pasted, "FOREIGN")],
             [Segment(MessageSegmentKind.Unclassified, "OLD"), Segment(MessageSegmentKind.Speech, "after")]]);

        newest.ShouldBe("after");
        withPrevious.ShouldBe("before after");
    }

    private static MessageSegment Segment(MessageSegmentKind kind, string text) => new(kind, text);

    [Test]
    public void Only_the_recall_searches_by_meaning_and_only_with_that_question()
    {
        SourceTokenScan.ScanApi([SearchCall], [RecallFile]).ShouldBeEmpty();
        Source(RecallFile).ShouldContain("MemoryMeaningQuery.Of(ownerMessages)");
    }

    [Test]
    public void The_run_loop_hands_the_recall_the_conversations_owner_messages()
    {
        ArgumentIsOwnerMessages(Source(RunLoopFile), RecallCall, RecallArgumentIndex).ShouldBeTrue();
        SourceTokenScan.ScanApi([RecallCall], [RunLoopFile]).ShouldBeEmpty();
    }

    [Test]
    public void The_search_sentence_reads_speech_and_never_foreign_text()
    {
        var source = Source(SentenceFile);

        source.ShouldContain("segment.Kind == MessageSegmentKind.Speech");
        source.ShouldContain("MemoryMeaningQuery.SpeechOf(message)");
        SourceTokenScan.Find(source, SentenceFile, ForbiddenTokens, []).ShouldBeEmpty();
    }

    [Test]
    public void Only_the_search_sentence_gets_the_answered_messages()
    {
        var recall = Source(RecallFile);

        recall.ShouldContain("sentences.Input(answeredMessages, activeItems, model)");
        LinesWith(Source(RunLoopFile), "ConversationAnsweredOwnerMessages").Count.ShouldBe(1);
        SourceTokenScan.ScanApi([".ConversationAnsweredOwnerMessages("], [RunLoopFile]).ShouldBeEmpty();
    }

    [Test]
    public void Only_the_recall_asks_for_a_search_sentence()
    {
        SourceTokenScan.ScanApi([SentenceInputCall, SentenceAskCall], [RecallFile]).ShouldBeEmpty();
        Source(RecallFile).ShouldContain(SentenceInputCall);
        Source(RecallFile).ShouldContain(SentenceAskCall);
    }

    [Test]
    public void The_search_sentence_goes_only_into_the_search()
    {
        var source = Source(RecallFile);

        LinesWith(source, SentenceResultPattern).ShouldBe(
        [
            "var made = input is null ? null : await sentences.AskAsync(model!, input, cancellationToken);",
            "var question = made ?? withPrevious;",
            "return (first, second, made is not null && second.Any(hit => offerable.ContainsKey(hit.ItemId)));",
        ]);
        LinesWith(source, SearchQuestionPattern).ShouldBe(
        [
            "var question = made ?? withPrevious;",
            "var second = first.Count == 0 || question.Length == 0",
            ": await SearchAsync(SecondSearch, ownerId, question, started, restLinked?.Token ?? linked.Token, cancellationToken);",
        ]);
        typeof(MemoryMeaningRecall).GetMethod(nameof(MemoryMeaningRecall.FindAsync))!.ReturnType.ShouldBe(
            typeof(Task<(IReadOnlyList<MemoryVectorHit>, IReadOnlyList<MemoryVectorHit>, bool)>));
    }

    private static List<string> LinesWith(string source, string pattern) =>
        source.Split('\n').Select(line => line.Trim())
            .Where(line => !line.StartsWith("//", StringComparison.Ordinal) && Regex.IsMatch(line, pattern)).ToList();

    [Test]
    public void The_scan_finds_a_pasted_segment_token()
    {
        SourceTokenScan.Find("var x = MessageSegmentKind.Pasted;", SelectionFile, ForbiddenTokens, []).ShouldContain("MessageSegmentKind.Pasted");
    }
}
