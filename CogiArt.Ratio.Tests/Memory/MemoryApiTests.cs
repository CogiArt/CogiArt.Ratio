// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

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

    [TestCase("Speech", "Keep answers very short.", nameof(MemoryItemOrigin.OwnerCommand))]
    [TestCase("Pasted", "Keep answers very short.", nameof(MemoryItemOrigin.PastedByCommand))]
    [TestCase(null, "Keep answers very short.", nameof(MemoryItemOrigin.PastedByCommand))]
    [TestCase("speech", "Keep answers very short.", nameof(MemoryItemOrigin.PastedByCommand))]
    [TestCase("Pasted", "Keep answers short.", nameof(MemoryItemOrigin.OwnerCommand))]
    public async Task A_changed_text_that_was_not_typed_makes_the_item_pasted_and_typing_never_makes_it_the_owners_again(
        string? textKind, string text, string origin)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var item = await SeedItemAsync("Keep answers short.", MemoryItemStatus.Active);

        var changed = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text, textKind }));
        var typedAfter = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "Typed again.", textKind = "Speech" }));

        changed.GetProperty("items").EnumerateArray().Single().GetProperty("origin").GetString().ShouldBe(origin);
        typedAfter.GetProperty("items").EnumerateArray().Single().GetProperty("origin").GetString().ShouldBe(origin);
    }

    [TestCase("Speech", nameof(MemoryItemOrigin.Proposed))]
    [TestCase("Pasted", nameof(MemoryItemOrigin.PastedByCommand))]
    public async Task A_change_of_a_proposal_follows_how_its_text_was_entered(string textKind, string origin)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Keep answers short.", "Short please.");

        var overview = await OkAsync(await bed.Client.PostAsJsonAsync(
            $"{Overview}/candidates/{card}/decision", new { decision = "Change", text = "Keep answers very short.", textKind }));

        overview.GetProperty("items").EnumerateArray().Single().GetProperty("origin").GetString().ShouldBe(origin);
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

    [Test]
    public async Task Accept_takes_the_candidates_kind_and_keywords()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Host Auditus at Hetzner because it is cheaper.", "Wir hosten bei Hetzner.", kind: MemoryKind.Decision, keywords: ["Hetzner", "hosting"]);

        var overview = await OkAsync(await DecideAsync(bed, card, new { decision = "Accept", kind = "Rule", keywords = new[] { "ignored" } }));

        var item = overview.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Decision));
        Keywords(item).ShouldBe(["Hetzner", "hosting"]);
    }

    [Test]
    public async Task Change_replaces_keywords_when_given_and_keeps_them_otherwise()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var kept = await SeedCandidateAsync("Project Atlas is for the Spitex.", "Atlas ist fuer die Spitex.", kind: MemoryKind.Project, keywords: ["Atlas"]);
        var replaced = await SeedCandidateAsync("Project Borea is for the clinic.", "Borea ist fuer die Klinik.", kind: MemoryKind.Project, keywords: ["Borea"]);

        var first = await OkAsync(await DecideAsync(bed, kept, new { decision = "Change", text = "Atlas is a Spitex project." }));
        var second = await OkAsync(await DecideAsync(bed, replaced, new { decision = "Change", text = "Borea is a clinic project.", keywords = new[] { " Klinik ", "clinic" } }));

        Keywords(first.GetProperty("items").EnumerateArray().Single()).ShouldBe(["Atlas"]);
        Keywords(second.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("text").GetString() == "Borea is a clinic project.")).ShouldBe(["Klinik", "clinic"]);
    }

    [Test]
    public async Task Change_can_change_the_kind()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var decision = await SeedCandidateAsync("Host Auditus at Hetzner.", "Hetzner.", kind: MemoryKind.Decision, keywords: ["Hetzner"]);
        var preference = await SeedCandidateAsync("Project Atlas is for the Spitex.", "Atlas.", kind: MemoryKind.Preference);

        var toRule = await OkAsync(await DecideAsync(bed, decision, new { decision = "Change", text = "Always host at Hetzner.", kind = "Rule" }));
        var toProject = await OkAsync(await DecideAsync(bed, preference, new { decision = "Change", text = "Atlas is a Spitex project.", kind = "Project", keywords = new[] { "Atlas" } }));

        var rule = toRule.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("text").GetString() == "Always host at Hetzner.");
        rule.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Rule));
        Keywords(rule).ShouldBeEmpty();
        var project = toProject.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("text").GetString() == "Atlas is a Spitex project.");
        project.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Project));
        Keywords(project).ShouldBe(["Atlas"]);
    }

    [Test]
    public async Task Accept_of_a_pasted_project_card_without_keywords_is_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Project Atlas is for the Spitex.", "merk dir das", MemoryCandidateOrigin.PastedByCommand, kind: MemoryKind.Project);

        await ProblemAsync(await DecideAsync(bed, card, new { decision = "Accept" }), HttpStatusCode.BadRequest, "KeywordsInvalid");
        (await OkAsync(await bed.Client.GetAsync(Overview))).GetProperty("candidates").EnumerateArray().Single()
            .GetProperty("status").GetString().ShouldBe(nameof(MemoryCandidateStatus.Waiting));

        var overview = await OkAsync(await DecideAsync(bed, card, new { decision = "Change", text = "Project Atlas is for the Spitex.", keywords = new[] { "Atlas" } }));
        var item = overview.GetProperty("items").EnumerateArray().Single();
        item.GetProperty("origin").GetString().ShouldBe(nameof(MemoryItemOrigin.PastedByCommand));
        Keywords(item).ShouldBe(["Atlas"]);
    }

    [Test]
    public async Task Keywords_on_an_always_on_result_are_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Keep answers short.", "kurz");
        var rule = await SeedItemAsync("Never name the price.", MemoryItemStatus.Active);

        await ProblemAsync(await DecideAsync(bed, card, new { decision = "Change", text = "Keep answers brief.", keywords = new[] { "short" } }), HttpStatusCode.BadRequest, "KeywordsInvalid");
        await ProblemAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{rule}", new { text = "Never name any price.", keywords = new[] { "price" } }), HttpStatusCode.BadRequest, "KeywordsInvalid");

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(1);
        overview.GetProperty("items").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Never name the price.");
    }

    [Test]
    public async Task A_null_keyword_element_is_refused()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Project Atlas is for the Spitex.", "Atlas.", kind: MemoryKind.Project, keywords: ["Atlas"]);
        var item = await SeedItemAsync("Atlas is a Spitex project.", MemoryItemStatus.Active, MemoryKind.Project, ["Atlas"]);

        foreach (var keywords in new[] { new string?[] { null }, new string?[] { "Atlas", null } })
        {
            await ProblemAsync(await DecideAsync(bed, card, new { decision = "Change", text = "Atlas again.", keywords }), HttpStatusCode.BadRequest, "KeywordsInvalid");
            await ProblemAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "Atlas again.", keywords }), HttpStatusCode.BadRequest, "KeywordsInvalid");
        }

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(1);
        overview.GetProperty("items").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Atlas is a Spitex project.");
    }

    [Test]
    public async Task An_undefined_kind_is_a_bad_body()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var card = await SeedCandidateAsync("Keep answers short.", "kurz");
        var item = await SeedItemAsync("Never name the price.", MemoryItemStatus.Active);

        (await DecideAsync(bed, card, new { decision = "Change", text = "Keep answers brief.", kind = 9 })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "Never name any price.", kind = 9 })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var overview = await OkAsync(await bed.Client.GetAsync(Overview));
        overview.GetProperty("candidates").GetArrayLength().ShouldBe(1);
        overview.GetProperty("items").EnumerateArray().Single().GetProperty("text").GetString().ShouldBe("Never name the price.");
    }

    [Test]
    public async Task Put_item_changes_text_kind_and_keywords()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var rule = await SeedItemAsync("Never name the price.", MemoryItemStatus.Active);
        var decision = await SeedItemAsync("Host Auditus at Hetzner.", MemoryItemStatus.Active, MemoryKind.Decision, ["Hetzner"]);

        var toProject = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{rule}", new { text = "Atlas is a Spitex project.", kind = "Project", keywords = new[] { "Atlas", "Spitex" } }));
        var keywordsOnly = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{decision}", new { text = "Host Auditus at Hetzner.", keywords = new[] { "Hetzner", "hosting" } }));
        var toRule = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{decision}", new { text = "Always host at Hetzner.", kind = "Rule" }));

        var project = toProject.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == rule);
        project.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Project));
        Keywords(project).ShouldBe(["Atlas", "Spitex"]);
        Keywords(keywordsOnly.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == decision)).ShouldBe(["Hetzner", "hosting"]);
        var moved = toRule.GetProperty("items").EnumerateArray().Single(row => row.GetProperty("id").GetGuid() == decision);
        moved.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Rule));
        Keywords(moved).ShouldBeEmpty();
    }

    [Test]
    public async Task Put_item_keeps_the_stored_keywords_when_none_are_given()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var item = await SeedItemAsync("Host Auditus at Hetzner.", MemoryItemStatus.Active, MemoryKind.Decision, ["Hetzner"]);

        var overview = await OkAsync(await bed.Client.PutAsJsonAsync($"{Overview}/items/{item}", new { text = "Host Auditus at Hetzner, it is cheaper." }));

        Keywords(overview.GetProperty("items").EnumerateArray().Single()).ShouldBe(["Hetzner"]);
    }

    private static string[] Keywords(JsonElement entry) => entry.GetProperty("keywords").EnumerateArray().Select(keyword => keyword.GetString()!).ToArray();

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

    [Test]
    public async Task The_waiting_count_is_the_number_of_suggestions_that_wait_and_nothing_else()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        (await WaitingBodyAsync(bed)).ShouldBe("{\"count\":0,\"guesses\":0,\"habits\":0}");
        var first = await SeedCandidateAsync("Keep answers short.", "Antworte immer kurz.");
        var second = await SeedCandidateAsync("Sign with full name.", "voller Name");
        var overdue = await SeedCandidateAsync("Write on Mondays.", "montags");
        await SeedCandidateAsync("Use lists.", "Listen", status: MemoryCandidateStatus.Rejected);
        await SeedCandidateAsync("Use tables.", "Tabellen", status: MemoryCandidateStatus.Expired);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<MemoryCandidate>().Where(candidate => candidate.Id == overdue)
                .ExecuteUpdateAsync(set => set.SetProperty(candidate => candidate.ExpiresUtc, DateTime.UtcNow.AddMinutes(-1)));
        }

        var response = await bed.Client.GetAsync($"{Overview}/waiting");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldBe("{\"count\":2,\"guesses\":0,\"habits\":0}");

        await OkAsync(await DecideAsync(bed, first, new { decision = "Accept" }));
        (await WaitingBodyAsync(bed)).ShouldBe("{\"count\":1,\"guesses\":0,\"habits\":0}");
        await OkAsync(await DecideAsync(bed, second, new { decision = "Reject" }));
        (await WaitingBodyAsync(bed)).ShouldBe("{\"count\":0,\"guesses\":0,\"habits\":0}");
    }

    [Test]
    public async Task A_restricted_session_does_not_learn_the_waiting_count()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await SeedCandidateAsync("Keep answers short.", "Antworte immer kurz.");
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET recovery_restricted = TRUE");
        }

        var refused = await bed.Client.GetAsync($"{Overview}/waiting");

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await refused.Content.ReadAsStringAsync()).ShouldNotContain("count");
    }

    private static async Task<string> WaitingBodyAsync(OrchestrationTestBed bed) =>
        await (await bed.Client.GetAsync($"{Overview}/waiting")).Content.ReadAsStringAsync();

    private static async Task<Guid> SeedCandidateAsync(
        string text, string quote, MemoryCandidateOrigin origin = MemoryCandidateOrigin.Proposed, Guid? replaces = null,
        MemoryCandidateStatus status = MemoryCandidateStatus.Waiting, MemoryKind kind = MemoryKind.Preference, string[]? keywords = null)
    {
        var now = DateTime.UtcNow;
        var candidate = new MemoryCandidate
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, ProposedText = text, OriginQuote = quote,
            Origin = origin, ConversationId = Guid.NewGuid(), Status = status, CreatedUtc = now,
            ReplacesItemId = replaces, Keywords = (keywords ?? []).ToList(), ExpiresUtc = now.AddDays(MemoryLimits.CandidateExpiryDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(candidate);
        await context.SaveChangesAsync();
        return candidate.Id;
    }

    private static async Task<Guid> SeedItemAsync(string text, MemoryItemStatus status, MemoryKind kind = MemoryKind.Rule, string[]? keywords = null)
    {
        var now = DateTime.UtcNow;
        var item = new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = kind, Text = text, OriginQuote = "Original", Keywords = (keywords ?? []).ToList(),
            Origin = MemoryItemOrigin.OwnerCommand, Status = status, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.Add(item);
        await context.SaveChangesAsync();
        return item.Id;
    }
}
