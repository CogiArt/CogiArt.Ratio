// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// The decision on a card that names an earlier entry: only the new one (accept, the earlier one is withdrawn), keep both
/// (<c>keepBoth</c>, the earlier one stays) or reject. Replacing also works across the groups of kinds, and keeping both works when the
/// earlier entry changed or went meanwhile; every other check of an accept still holds.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryKeepBothApiTests
{
    private const string Overview = "/api/memory";

    [TestCase(MemoryKind.Rule, MemoryKind.Project)]
    [TestCase(MemoryKind.Project, MemoryKind.Preference)]
    [TestCase(MemoryKind.Preference, MemoryKind.Decision)]
    public async Task Only_the_new_one_replaces_the_earlier_entry_across_the_groups(MemoryKind oldKind, MemoryKind newKind)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", oldKind);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", newKind, old);

        var overview = await OkAsync(await DecideAsync(bed, candidate, new { decision = "Accept" }));

        // A card still on screen learns from this answer that the earlier entry is gone, so it has to stay listed.
        overview.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == old)
            .GetProperty("status").GetString().ShouldBe(nameof(MemoryItemStatus.Withdrawn));
        var items = await ItemsAsync();
        var replaced = items.Single(item => item.Id == old);
        var stored = items.Single(item => item.Id != old);
        replaced.Status.ShouldBe(MemoryItemStatus.Withdrawn);
        replaced.SupersededById.ShouldBe(stored.Id);
        stored.Kind.ShouldBe(newKind);
        stored.Keywords.ShouldBe(MemoryKinds.IsAnchored(newKind) ? ["Meier"] : []);
    }

    [TestCase(MemoryKind.Rule, MemoryKind.Rule)]
    [TestCase(MemoryKind.Rule, MemoryKind.Project)]
    [TestCase(MemoryKind.Project, MemoryKind.Preference)]
    public async Task Keeping_both_stores_the_new_entry_and_leaves_the_earlier_one(MemoryKind oldKind, MemoryKind newKind)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", oldKind);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", newKind, old);

        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Accept", keepBoth = true }));

        var items = await ItemsAsync();
        items.Select(item => item.Status).ShouldBe([MemoryItemStatus.Active, MemoryItemStatus.Active]);
        items.ShouldAllBe(item => item.SupersededById == null);
        (await CandidateStatusAsync(candidate)).ShouldBe(MemoryCandidateStatus.Accepted);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Keeping_both_works_when_the_earlier_entry_changed_or_went_meanwhile(bool withdrawn)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Project, old);
        await ChangeOldAsync(bed, old, withdrawn);

        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Accept", keepBoth = true }));

        (await CandidateStatusAsync(candidate)).ShouldBe(MemoryCandidateStatus.Accepted);
        (await ItemsAsync()).Single(item => item.Id == old).Status.ShouldBe(withdrawn ? MemoryItemStatus.Withdrawn : MemoryItemStatus.Active);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Only_the_new_one_still_lapses_when_the_earlier_entry_changed_or_went_meanwhile(bool withdrawn)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Project, old);
        await ChangeOldAsync(bed, old, withdrawn);

        var answer = await DecideAsync(bed, candidate, new { decision = "Accept" });

        answer.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CandidateStatusAsync(candidate)).ShouldBe(MemoryCandidateStatus.Expired);
        (await ItemsAsync()).Count.ShouldBe(1);
    }

    [Test]
    public async Task Rejecting_leaves_the_earlier_entry_also_when_keep_both_is_sent_along()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Project, old);

        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Reject", keepBoth = true }));

        (await CandidateStatusAsync(candidate)).ShouldBe(MemoryCandidateStatus.Rejected);
        (await ItemsAsync()).Single().Status.ShouldBe(MemoryItemStatus.Active);
    }

    [Test]
    public async Task A_change_with_keep_both_leaves_the_earlier_entry()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Rule, old);

        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Change", text = "Meier gets 13 percent.", keepBoth = true }));

        (await ItemsAsync()).Count(item => item.Status == MemoryItemStatus.Active).ShouldBe(2);
    }

    [Test]
    public async Task A_change_with_keep_both_works_when_the_earlier_entry_is_already_gone()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var candidate = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Rule, old);
        await ChangeOldAsync(bed, old, withdrawn: true);

        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Change", text = "Meier gets 13 percent.", keepBoth = true }));

        (await ItemsAsync()).Single(item => item.Status == MemoryItemStatus.Active).Text.ShouldBe("Meier gets 13 percent.");
    }

    [Test]
    public async Task Two_cards_on_the_same_earlier_entry_can_be_answered_one_after_the_other()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Rule);
        var first = await SeedCandidateAsync("Meier gets 12 percent.", MemoryKind.Project, old);
        var second = await SeedCandidateAsync("Meier pays within 45 days.", MemoryKind.Project, old);

        await OkAsync(await DecideAsync(bed, first, new { decision = "Accept" }));
        await OkAsync(await DecideAsync(bed, second, new { decision = "Accept", keepBoth = true }));

        (await ItemsAsync()).Count(item => item.Status == MemoryItemStatus.Active).ShouldBe(2);
    }

    [Test]
    public async Task Keeping_both_is_refused_when_the_block_is_full_and_only_the_new_one_still_fits()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync(new string('o', 290), MemoryKind.Rule);
        await FillAlwaysOnAsync(bed);
        var candidate = await SeedCandidateAsync(new string('n', 290), MemoryKind.Rule, old);

        var refused = await DecideAsync(bed, candidate, new { decision = "Accept", keepBoth = true });

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).ShouldContain("MemoryFull");
        (await CandidateStatusAsync(candidate)).ShouldBe(MemoryCandidateStatus.Waiting);
        await OkAsync(await DecideAsync(bed, candidate, new { decision = "Accept" }));
    }

    [Test]
    public async Task A_new_rule_replacing_a_project_needs_room_in_the_always_on_block()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Meier gets 10 percent.", MemoryKind.Project);
        await FillAlwaysOnAsync(bed);
        var candidate = await SeedCandidateAsync(new string('n', 290), MemoryKind.Rule, old);

        var refused = await DecideAsync(bed, candidate, new { decision = "Accept" });

        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ItemsAsync()).Single(item => item.Id == old).Status.ShouldBe(MemoryItemStatus.Active);
    }

    private static Task<HttpResponseMessage> DecideAsync(OrchestrationTestBed bed, Guid candidate, object body) =>
        bed.Client.PostAsJsonAsync($"{Overview}/candidates/{candidate}/decision", body);

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ChangeOldAsync(OrchestrationTestBed bed, Guid old, bool withdrawn)
    {
        await Task.Delay(20);
        var response = withdrawn
            ? await bed.Client.PostAsync($"{Overview}/items/{old}/withdraw", null)
            : await bed.Client.PutAsJsonAsync($"{Overview}/items/{old}", new { text = "Meier gets 11 percent.", textKind = "Speech" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task FillAlwaysOnAsync(OrchestrationTestBed bed)
    {
        await using var scope = bed.Factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMemoryStore>();
        var index = 0;
        while ((await store.ActivateItemAsync(
            new MemoryActivation(
                SingleOwnerId.OwnerId, MemoryKind.Rule, $"{index:D3} " + new string('y', 290), "q", MemoryItemOrigin.OwnerCommand, null, null, null, []),
            CancellationToken.None)).Outcome == MemoryOutcome.Done)
        {
            index++;
        }
    }

    private static async Task<List<MemoryItem>> ItemsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Set<MemoryItem>().Where(item => !item.Text.Contains("yyyy")).ToListAsync();
    }

    private static async Task<MemoryCandidateStatus> CandidateStatusAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Set<MemoryCandidate>().SingleAsync(candidate => candidate.Id == id)).Status;
    }

    private static async Task<Guid> SeedCandidateAsync(string text, MemoryKind kind, Guid replaces)
    {
        var now = DateTime.UtcNow;
        var candidate = new MemoryCandidate
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, ProposedText = text, OriginQuote = "Meier bekommt 12",
            Origin = MemoryCandidateOrigin.Proposed, ConversationId = Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting, CreatedUtc = now,
            ReplacesItemId = replaces, Keywords = MemoryKinds.IsAnchored(kind) ? ["Meier"] : [], ExpiresUtc = now.AddDays(MemoryLimits.CandidateExpiryDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(candidate);
        await context.SaveChangesAsync();
        return candidate.Id;
    }

    private static async Task<Guid> SeedItemAsync(string text, MemoryKind kind)
    {
        var now = DateTime.UtcNow;
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, Text = text, OriginQuote = "Original",
            Keywords = MemoryKinds.IsAnchored(kind) ? ["Meier"] : [], Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active,
            CreatedUtc = now, ChangedUtc = now, ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
