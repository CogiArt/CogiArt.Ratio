// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Guard of heard text (rule 6). Every file that reads the owner's segments is listed, and every file that takes heard text as the
/// owner's request is listed: a new reader has to be decided here. A card, a confirmation and a decision on a proposal are answered only
/// by their own routes, which never read a run's words.
/// </summary>
[TestFixture]
public class HeardTextGuardTests
{
    private const string SegmentPattern =
        @"\bMessageSegment(Kind)?\b|\.OwnerSegments|\.Segments|ConversationOwnerMessages\(|ConversationAnsweredOwnerMessages\(|IsOwnersRequest";
    private const string HeardPattern = @"\bHeard\b|IsOwnersRequest|HasHeard";

    private static readonly string[] SegmentReaders =
    [
        "Application/AboutMe/AboutMePrefillReader.cs",
        "Application/Actions/ActionRecorder.cs",
        "Application/Memory/IMemoryStore.cs",
        "Application/Memory/MemoryMeaningQuery.cs",
        "Application/Memory/MemoryMeaningRecall.cs",
        "Application/Memory/MemoryPassInputBuilder.cs",
        "Application/Memory/MemoryPassRequest.cs",
        "Application/Memory/MemoryPassRunner.cs",
        "Application/Memory/MemoryPastedHint.cs",
        "Application/Memory/MemorySearchSentence.cs",
        "Application/Memory/MemorySelection.cs",
        "Application/Orchestration/ConversationOverviews.cs",
        "Application/Orchestration/MessageSegment.cs",
        "Application/Orchestration/MessageSegmentKind.cs",
        "Application/Orchestration/OrchestrationRunLoop.cs",
        "Application/Orchestration/OrchestrationRunState.cs",
        "Application/Orchestration/OrchestrationRunStore.cs",
        "Application/Orchestration/OrchestrationService.cs",
        "Application/Orchestration/PastedTextWrapper.cs",
        "Application/Orchestration/RunMessageView.cs",
        "Application/Orchestration/RunRecord.cs",
        "Application/Reading/GuessReader.cs",
        "Application/Reading/ReadingMessages.cs",
        "Infrastructure/Persistence/Memory/MemoryStore.cs",
        "Presentation/Endpoints/MemoryEndpoints.cs",
        "Presentation/Endpoints/RunInputSegments.cs",
    ];

    private static readonly string[] HeardReaders =
    [
        "Application/AboutMe/AboutMePrefillReader.cs",
        "Application/Memory/MemoryMeaningQuery.cs",
        "Application/Memory/MemoryPass.cs",
        "Application/Memory/MemoryPassInput.cs",
        "Application/Memory/MemoryPassInputBuilder.cs",
        "Application/Memory/MemoryPastedHint.cs",
        "Application/Memory/MemorySearchSentence.cs",
        "Application/Memory/MemorySelection.cs",
        "Application/Orchestration/ConversationOverviews.cs",
        "Application/Orchestration/MessageSegment.cs",
        "Application/Orchestration/OrchestrationRunState.cs",
        "Application/Orchestration/OrchestrationService.cs",
        "Application/Orchestration/PastedTextWrapper.cs",
        "Presentation/Constants/RunSegmentKinds.cs",
        "Presentation/Endpoints/RunInputSegments.cs",
        "Presentation/Endpoints/RunSegmentInput.cs",
    ];

    [Test]
    public void Every_reader_of_the_owners_segments_is_listed() => Naming(SegmentPattern).ShouldBe(SegmentReaders, ignoreOrder: true);

    [Test]
    public void Every_reader_that_takes_heard_text_as_the_owners_request_is_listed() =>
        Naming(HeardPattern).ShouldBe(HeardReaders, ignoreOrder: true);

    [Test]
    public void A_confirmation_and_a_decision_on_a_proposal_never_read_a_runs_words()
    {
        var confirmation = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Presentation/Endpoints/OwnerConfirmationEndpoint.cs"));

        Regex.IsMatch(confirmation, SegmentPattern).ShouldBeFalse();
        Regex.IsMatch(confirmation, HeardPattern).ShouldBeFalse();
        SourceTokenScan.ScanApi(
                ["RejectCandidateAsync", "WithdrawItemAsync", "DeleteItemAsync", "DeleteCandidateAsync", "ChangeItemAsync"],
                ["Presentation/Endpoints/MemoryEndpoints.cs", "Application/Memory/IMemoryStore.cs", "Infrastructure/Persistence/Memory/MemoryStore.cs"])
            .ShouldBeEmpty();
    }

    [TestCase("string Of(IReadOnlyList<MessageSegment> message) => message[0].Text;", SegmentPattern)]
    [TestCase("if (segment is { Heard: true }) { }", HeardPattern)]
    public void The_scan_finds_a_new_reader(string source, string pattern) => Regex.IsMatch(source, pattern).ShouldBeTrue();

    private static List<string> Naming(string pattern) =>
        RepositoryPaths.OwnApiSourceFiles()
            .Where(path => Regex.IsMatch(File.ReadAllText(path), pattern))
            .Select(RepositoryPaths.Relative)
            .ToList();
}
