// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Tests.Integration;
using Klacks.Regista.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// Two passes of one owner that overlap (both read the memory before either writes): the same proposal is stored once, a proposal
/// whose text became an active item meanwhile is not stored, and the offers of one conversation stay within the limit.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryPassOverlapTests
{
    private static readonly TimeSpan GateTimeout = TimeSpan.FromSeconds(20);
    private static readonly Guid Conversation = Guid.NewGuid();

    [Test]
    public async Task Two_overlapping_passes_with_the_same_proposal_store_exactly_one_waiting_candidate()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var barrier = new Barrier(2);
        EnqueueAfterBarrier(bed, barrier, Output(Entry("Keep answers short.", "mir bitte kurz")));
        EnqueueAfterBarrier(bed, barrier, Output(Entry("keep  answers short.", "mir bitte kurz")));

        await Task.WhenAll(Task.Run(() => PassAsync(bed)), Task.Run(() => PassAsync(bed)));

        (await CandidatesAsync()).ShouldHaveSingleItem().Status.ShouldBe(MemoryCandidateStatus.Waiting);
    }

    [Test]
    public async Task A_proposal_whose_text_became_an_active_item_during_the_model_call_is_not_stored_as_a_candidate()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        bed.PassLlm.Steps.Enqueue(_ =>
        {
            entered.Set();
            release.Wait(GateTimeout).ShouldBeTrue();
            return ScriptedLlm.Text(Output(Entry("Keep answers short.", "mir bitte kurz")));
        });

        var pass = Task.Run(() => PassAsync(bed));
        (await Task.Run(() => entered.Wait(GateTimeout))).ShouldBeTrue();
        await using (var scope = bed.Factory.Services.CreateAsyncScope())
        {
            var activated = await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActivateItemAsync(
                new MemoryActivation(SingleOwnerId.OwnerId, MemoryKind.Preference, "Keep answers short.", "q", MemoryItemOrigin.OwnerCommand, null, null, null, []),
                CancellationToken.None);
            activated.Outcome.ShouldBe(MemoryOutcome.Done);
        }

        release.Set();
        var result = await pass;

        result.Offered.ShouldBeEmpty();
        (await CandidatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Overlapping_passes_of_one_conversation_never_offer_more_than_the_limit()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        using var barrier = new Barrier(2);
        EnqueueAfterBarrier(bed, barrier, Output(Entry("Keep answers short.", "mir bitte kurz"), Entry("Use metric units.", "mir bitte kurz")));
        EnqueueAfterBarrier(bed, barrier, Output(Entry("Prefer tables.", "mir bitte kurz"), Entry("Greet formally.", "mir bitte kurz")));

        var results = await Task.WhenAll(Task.Run(() => PassAsync(bed)), Task.Run(() => PassAsync(bed)));

        results.Sum(result => result.Offered.Count).ShouldBe(MemoryLimitsOffers());
        (await CandidatesAsync()).Count.ShouldBe(4);
        (await CandidatesAsync()).Count(candidate => candidate.OfferedInConversation == Conversation).ShouldBe(MemoryLimitsOffers());
    }

    private static int MemoryLimitsOffers() => MemoryLimits.OffersPerConversation;

    private static void EnqueueAfterBarrier(OrchestrationTestBed bed, Barrier barrier, string output) =>
        bed.PassLlm.Steps.Enqueue(_ =>
        {
            barrier.SignalAndWait(GateTimeout).ShouldBeTrue();
            return ScriptedLlm.Text(output);
        });

    private static async Task<MemoryPassResult> PassAsync(OrchestrationTestBed bed)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        IReadOnlyList<IReadOnlyList<MessageSegment>> messages = [[new MessageSegment(MessageSegmentKind.Speech, "Antworte mir bitte kurz.")]];
        return await scope.ServiceProvider.GetRequiredService<MemoryPass>()
            .RunAsync(new MemoryPassRequest(SingleOwnerId.OwnerId, Conversation, messages), CancellationToken.None);
    }

    private static string Entry(string text, string quote) =>
        $"{{\"kind\":\"Preference\",\"text\":\"{text}\",\"quote\":\"{quote}\",\"replacesItemId\":null,\"command\":false}}";

    private static string Output(params string[] entries) => "{\"entries\":[" + string.Join(",", entries) + "]}";

    private static async Task<List<MemoryCandidate>> CandidatesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryCandidate>().AsNoTracking().ToListAsync();
    }
}
