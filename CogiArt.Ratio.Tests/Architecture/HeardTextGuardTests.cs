// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Guard of heard text (rule 6). It lists files, not every reader: every file that names the owner's segments, and every file that
/// takes heard text as the owner's request, so a new such file has to be decided here. A file that only receives the words already
/// taken out of the segments is not seen. The files that only carry a proposal's heard mark are listed apart.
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
        "Application/Drafts/CorrectionAsker.cs",
        "Application/Drafts/CorrectionWords.cs",
        "Application/Habits/HabitStateReader.cs",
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
        "Application/Orchestration/OrchestrationRunLoop.cs",
        "Application/Orchestration/OrchestrationRunState.cs",
        "Application/Orchestration/OrchestrationService.cs",
        "Application/Orchestration/PastedTextWrapper.cs",
        "Presentation/Constants/RunSegmentKinds.cs",
        "Presentation/Endpoints/RunInputSegments.cs",
        "Presentation/Endpoints/RunSegmentInput.cs",
    ];

    private static readonly string[] ProposalMarkFiles =
    [
        "Application/Memory/MemoryCandidateView.cs",
        "Domain/Memory/MemoryCandidate.cs",
        "Infrastructure/Persistence/Memory/MemoryModelConfiguration.cs",
    ];

    [Test]
    public void Every_reader_of_the_owners_segments_is_listed() => Naming(SegmentPattern).ShouldBe(SegmentReaders, ignoreOrder: true);

    [Test]
    public void Every_reader_that_takes_heard_text_as_the_owners_request_is_listed() =>
        Naming(HeardPattern).ShouldBe(HeardReaders.Concat(ProposalMarkFiles), ignoreOrder: true);

    [Test]
    public void The_confirmation_route_reads_no_segment_and_only_the_memory_route_rejects_withdraws_deletes_or_changes()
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
