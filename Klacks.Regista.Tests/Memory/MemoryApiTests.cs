// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Tests.Integration;
using Klacks.Regista.Tests.Orchestration;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The owner's memory routes: the overview with counts; accept, change-and-accept and reject a candidate; change, withdraw and delete an
/// item; delete a rejected candidate. Every change answers with the new overview. A text the owner writes is stored exactly as written,
/// with no model call. Refusals carry a problem code: TextInvalid (400), MemoryFull, NotAllowed, Duplicate, ReplacedItemChanged (409); unknown entries 404;
/// a write without the guard header 403.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryApiTests
{
    private const string Overview = "/api/memory";

    [Test]
    public async Task Accepting_a_candidate_stores_its_English_text_with_the_original_sentence()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Keep answers short.", "Antworte immer kurz.");

        var overview = await OkAsync(await DecideAsync(bed, candidate, new { decision = "Accept" }));

        var item = overview.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("text").GetString().ShouldBe("Keep answers short.");
        item.GetProperty("originQuote").GetString().ShouldBe("Antworte immer kurz.");
        item.GetProperty("origin").GetString().ShouldBe(nameof(MemoryItemOrigin.Proposed));
        overview.GetProperty("counts").GetProperty("kept").GetInt32().ShouldBe(1);
        bed.Llm.Requests.ShouldBeEmpty();
        bed.PassLlm.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Changing_a_candidate_stores_the_owners_text_as_written()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Keep answers short.", "Antworte immer kurz.");

        var overview = await OkAsync(await DecideAsync(bed, candidate, new { decision = "Change", text = "Antworte höchstens in drei Sätzen." }));

        overview.GetProperty("items").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Antworte höchstens in drei Sätzen.");
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(0);
        bed.PassLlm.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Rejecting_keeps_the_candidate_as_rejected_and_it_can_then_be_deleted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Sign with full name.", "voller Name");

        var rejected = await OkAsync(await DecideAsync(bed, candidate, new { decision = "Reject" }));
        rejected.GetProperty("candidates").EnumerateArray().Single().GetProperty("status").GetString().ShouldBe(nameof(MemoryCandidateStatus.Rejected));
        rejected.GetProperty("counts").GetProperty("rejected").GetInt32().ShouldBe(1);

        var deleted = await OkAsync(await bed.Client.DeleteAsync($"{Overview}/candidates/{candidate}"));
        deleted.GetProperty("candidates").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task The_overview_lists_an_expired_candidate_and_it_can_be_deleted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Sign with full name.", "voller Name", status: MemoryCandidateStatus.Expired);

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));
        overview.GetProperty("expired").EnumerateArray().Single().GetProperty("id").GetGuid().ShouldBe(candidate);
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(0);

        var deleted = await OkAsync(await bed.Client.DeleteAsync($"{Overview}/candidates/{candidate}"));
        deleted.GetProperty("expired").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task An_empty_pasted_command_card_cannot_be_accepted_as_it_is()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync(string.Empty, "merk dir das", MemoryCandidateOrigin.PastedByCommand);

        var refused = await DecideAsync(bed, card, new { decision = "Accept" });
        await ProblemAsync(refused, HttpStatusCode.BadRequest, "TextInvalid");

        var overview = await OkAsync(await DecideAsync(bed, card, new { decision = "Change", text = "Never send without asking." }));
        overview.GetProperty("items").EnumerateArray().Single().GetProperty("origin").GetString().ShouldBe(nameof(MemoryItemOrigin.PastedByCommand));
    }

    [Test]
    public async Task A_project_card_without_keywords_cannot_be_accepted()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Project Atlas is for the Spitex.", "Atlas ist fuer die Spitex.", kind: MemoryKind.Project);

        await ProblemAsync(await DecideAsync(bed, card, new { decision = "Accept" }), HttpStatusCode.BadRequest, "KeywordsInvalid");

        (await OkAsync(await bed.Client.GetAsync(Overview))).GetProperty("candidates").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task The_overview_carries_keywords_and_counts_per_kind()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedCandidateAsync("Keep answers short.", "kurz");

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));

        overview.GetProperty("candidates").EnumerateArray().Single().GetProperty("keywords").GetArrayLength().ShouldBe(0);
        var kinds = overview.GetProperty("countsByKind").EnumerateArray().ToList();
        kinds.Select(entry => entry.GetProperty("kind").GetString()).ShouldBe(["Preference", "Rule", "Project", "Decision"]);
        kinds[0].GetProperty("proposed").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task A_full_memory_refuses_with_MemoryFull()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        for (var index = 0; index < 19; index++)
        {
            await SeedItemAsync($"{index:D2} " + new string('f', MemoryLimits.ItemMaxChars - 3), MemoryItemStatus.Active);
        }

        var candidate = await SeedCandidateAsync("One more " + new string('m', MemoryLimits.ItemMaxChars - 9), "noch eins");

        await ProblemAsync(await DecideAsync(bed, candidate, new { decision = "Accept" }), HttpStatusCode.Conflict, "MemoryFull");
    }

    [Test]
    public async Task Change_withdraw_and_delete_follow_the_item_state()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var item = await SeedItemAsync("Keep answers short.", MemoryItemStatus.Active);
        await SeedItemAsync("Use metric units.", MemoryItemStatus.Active);

        (await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "Halte dich kurz." })))
            .GetProperty("items").EnumerateArray().Select(row => row.GetProperty("text").GetString()).ShouldContain("Halte dich kurz.");
        await ProblemAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "use metric units." }), HttpStatusCode.Conflict, "Duplicate");
        await ProblemAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = " " }), HttpStatusCode.BadRequest, "TextInvalid");
        await ProblemAsync(await bed.Client.DeleteAsync($"{Overview}/items/{item}"), HttpStatusCode.Conflict, "NotAllowed");
        (await OkAsync(await bed.Client.PostAsync($"{Overview}/items/{item}/withdraw", null)))
            .GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == item)
            .GetProperty("status").GetString().ShouldBe(nameof(MemoryItemStatus.Withdrawn));
        (await OkAsync(await bed.Client.DeleteAsync($"{Overview}/items/{item}"))).GetProperty("items").GetArrayLength().ShouldBe(1);
    }

    [Test]
    public async Task A_change_card_is_refused_when_the_replaced_item_changed_or_was_withdrawn_meanwhile()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var edited = await SeedItemAsync("Answer in three sentences.", MemoryItemStatus.Active);
        var alsoEdited = await SeedItemAsync("Never name the price.", MemoryItemStatus.Active);
        var withdrawn = await SeedItemAsync("Greet by first name.", MemoryItemStatus.Active);
        var editedCard = await SeedCandidateAsync("Answer in two sentences.", "zwei Sätze", replaces: edited);
        var changedCard = await SeedCandidateAsync("Name the price on request.", "Preis", replaces: alsoEdited);
        var withdrawnCard = await SeedCandidateAsync("Greet formally.", "förmlich", replaces: withdrawn);
        await Task.Delay(50);
        await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{edited}", new { text = "Answer in four sentences." }));
        await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{alsoEdited}", new { text = "Never name any price." }));
        await OkAsync(await bed.Client.PostAsync($"{Overview}/items/{withdrawn}/withdraw", null));

        await ProblemAsync(await DecideAsync(bed, editedCard, new { decision = "Accept" }), HttpStatusCode.Conflict, "ReplacedItemChanged");
        await ProblemAsync(await DecideAsync(bed, changedCard, new { decision = "Change", text = "Answer briefly." }), HttpStatusCode.Conflict, "ReplacedItemChanged");
        await ProblemAsync(await DecideAsync(bed, withdrawnCard, new { decision = "Accept" }), HttpStatusCode.Conflict, "ReplacedItemChanged");

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(0);
        overview.GetProperty("expired").EnumerateArray().Select(row => row.GetProperty("id").GetGuid())
            .ShouldBe([editedCard, changedCard, withdrawnCard], ignoreOrder: true);
        overview.GetProperty("expired").EnumerateArray().Select(row => row.GetProperty("status").GetString())
            .ShouldAllBe(status => status == nameof(MemoryCandidateStatus.Expired));
        overview.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == edited)
            .GetProperty("text").GetString().ShouldBe("Answer in four sentences.");
    }

    [Test]
    public async Task A_change_card_with_an_unchanged_replaced_item_replaces_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var old = await SeedItemAsync("Answer in three sentences.", MemoryItemStatus.Active);
        var card = await SeedCandidateAsync("Answer in two sentences.", "zwei Sätze", replaces: old);

        var overview = await OkAsync(await DecideAsync(bed, card, new { decision = "Accept" }));

        overview.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == old)
            .GetProperty("status").GetString().ShouldBe(nameof(MemoryItemStatus.Withdrawn));
    }

    [Test]
    public async Task An_undefined_decision_is_refused_and_activates_nothing()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Keep answers short.", "kurz");

        (await DecideAsync(bed, candidate, new { decision = 7 })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await OkAsync(await bed.Client.GetAsync(Overview))).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Unknown_entries_give_404_and_writes_need_the_guard_header()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var candidate = await SeedCandidateAsync("Keep answers short.", "kurz");

        (await DecideAsync(bed, Guid.NewGuid(), new { decision = "Accept" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bed.Client.PostAsync($"{Overview}/items/{Guid.NewGuid()}/withdraw", null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DecideAsync(bed, candidate, new { text = "x" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var withoutGuard = await bed.SignedInClientWithoutGuardHeaderAsync();
        (await withoutGuard.GetAsync(Overview)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await withoutGuard.PostAsJsonAsync($"{Overview}/candidates/{candidate}/decision", new { decision = "Accept" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OkAsync(await bed.Client.GetAsync(Overview))).GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    private static Task<HttpResponseMessage> DecideAsync(OrchestrationTestBed bed, Guid candidateId, object body) =>
        bed.Client.PostAsJsonAsync($"{Overview}/candidates/{candidateId}/decision", body);

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    private static async Task ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(status, body);
        JsonDocument.Parse(body).RootElement.GetProperty("code").GetString().ShouldBe(code);
    }

    private static async Task<Guid> SeedCandidateAsync(
        string text, string quote, MemoryCandidateOrigin origin = MemoryCandidateOrigin.Proposed, Guid? replaces = null,
        MemoryCandidateStatus status = MemoryCandidateStatus.Waiting, MemoryKind kind = MemoryKind.Preference)
    {
        var now = DateTime.UtcNow;
        var candidate = new MemoryCandidate
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, ProposedText = text, OriginQuote = quote,
            Origin = origin, ConversationId = Guid.NewGuid(), Status = status, CreatedUtc = now,
            ReplacesItemId = replaces, ExpiresUtc = now.AddDays(MemoryLimits.CandidateExpiryDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(candidate);
        await context.SaveChangesAsync();
        return candidate.Id;
    }

    private static async Task<Guid> SeedItemAsync(string text, MemoryItemStatus status)
    {
        var now = DateTime.UtcNow;
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = text, OriginQuote = "Original",
            Origin = MemoryItemOrigin.OwnerCommand, Status = status, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
