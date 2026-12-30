// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The offer of help against the real routes and tables: the switch, the day, the answers and the counter.</summary>
[TestFixture]
[NonParallelizable]
public class PromiseOfferApiTests
{
    private const string Offers = PromiseBed.Base + "/offers/";

    [Test]
    public async Task The_switch_is_off_by_default_needs_the_reading_and_falls_with_it()
    {
        await using var bed = await PromiseBed.StartAsync(on: false);
        (await bed.StateAsync()).GetProperty("offersEnabled").GetBoolean().ShouldBeFalse();
        (await bed.PostAsync(Offers + "on")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await bed.OfferAsync()).ShouldBeNull();

        await bed.PostAsync(PromiseBed.Base + "/on");
        (await bed.PostAsync(Offers + "on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bed.StateAsync()).GetProperty("offersEnabled").GetBoolean().ShouldBeTrue();
        await bed.PostAsync(PromiseBed.Base + "/off");
        await bed.PostAsync(PromiseBed.Base + "/on");

        (await bed.StateAsync()).GetProperty("offersEnabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_get_notes_nothing_and_the_line_of_today_stays_over_reloads()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.OfferableAsync("first", "second");
        await bed.StateAsync();
        (await ReadingBed.CountAsync("promises", "offered_utc IS NOT NULL")).ShouldBe(0);

        var today = await bed.OfferAsync();

        today.ShouldNotBeNull();
        (await bed.OfferAsync()).ShouldBe(today);
        (await ReadingBed.CountAsync("promises", "offered_utc IS NOT NULL")).ShouldBe(1);
    }

    [Test]
    public async Task An_unanswered_offer_never_comes_again_and_the_next_day_takes_another_line()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.OfferableAsync("first", "second");
        var today = await bed.OfferAsync();

        bed.Clock.MoveTo(2, PromiseBed.Morning);
        var next = await bed.OfferAsync();

        next.ShouldNotBeNull();
        next.ShouldNotBe(today);
        bed.Clock.MoveTo(3, PromiseBed.Morning);
        (await bed.OfferAsync()).ShouldBeNull();
    }

    [Test]
    public async Task An_ended_line_is_not_offered_gets_no_successor_that_day_and_comes_back_with_undo()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.OfferableAsync("first", "second");
        var today = (await bed.OfferAsync())!;
        var id = await bed.LineAsync(today);

        await bed.DecideAsync(id, "Done");
        (await bed.OfferAsync()).ShouldBeNull();
        (await bed.AnswerAsync(id, "No")).ShouldBe(HttpStatusCode.NotFound);

        await bed.DecideAsync(id, "Undo");
        (await bed.OfferAsync()).ShouldBe(today);
    }

    [Test]
    public async Task A_deleted_conversation_takes_the_offer_and_no_second_one_follows_that_day()
    {
        await using var bed = await PromiseBed.StartAsync();
        var runId = await bed.OfferableAsync("gone");
        (await bed.OfferAsync()).ShouldBe("gone");
        await bed.SayAsync();
        bed.Clock.MoveTo(1, PromiseBed.Morning + TimeSpan.FromHours(1));

        (await bed.Bed.Client.DeleteAsync($"/api/conversations/{runId}")).IsSuccessStatusCode.ShouldBeTrue();

        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
        (await bed.OfferAsync()).ShouldBeNull();
        (await ReadingBed.CountAsync("promise_switches", "last_offer_utc IS NOT NULL")).ShouldBe(1);
    }

    [Test]
    public async Task A_no_leaves_the_line_open_and_an_answer_is_taken_once_for_the_offered_line_only()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.OfferableAsync("first", "second");
        var today = (await bed.OfferAsync())!;
        var id = await bed.LineAsync(today);
        var other = await bed.LineAsync(today == "first" ? "second" : "first");

        (await bed.AnswerAsync(other, "No")).ShouldBe(HttpStatusCode.NotFound);
        (await bed.AnswerAsync(id, "Perhaps")).ShouldBe(HttpStatusCode.BadRequest);
        (await bed.AnswerAsync(id, "Yes")).ShouldBe(HttpStatusCode.BadRequest);
        (await ReadingBed.CountAsync("promises", "offer_answer IS NOT NULL")).ShouldBe(0);
        (await bed.AnswerAsync(id, "No")).ShouldBe(HttpStatusCode.OK);
        (await bed.AnswerAsync(id, "No")).ShouldBe(HttpStatusCode.NotFound);

        (await bed.OfferAsync()).ShouldBeNull();
        (await bed.LinesAsync()).Single(line => line.GetProperty("id").GetGuid() == id).GetProperty("end").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task Three_no_slow_the_offers_five_stop_them_and_switching_on_starts_the_counter_anew()
    {
        await using var bed = await PromiseBed.StartAsync();
        // One line for each of the five no, one for the unanswered question after eight days, one for the offer after switching on again.
        await bed.OfferableAsync("m1", "m2", "m3", "m4", "m5", "m6", "m7");
        for (var number = 1; number <= 3; number++)
        {
            await NoAsync(bed);
        }

        var three = await bed.StateAsync();
        three.GetProperty("offerHint").GetProperty("wrong").GetInt32().ShouldBe(3);
        three.GetProperty("offersHalted").GetBoolean().ShouldBeFalse();
        // The slow counter: two days after the last question there is none, eight days after it there is one again.
        await LastOfferDaysAgoAsync(bed, 2);
        (await bed.OfferAsync()).ShouldBeNull();
        await LastOfferDaysAgoAsync(bed, 8);
        (await bed.OfferAsync()).ShouldNotBeNull();
        await ForgetDayAsync();
        await NoAsync(bed);
        await ForgetDayAsync();
        await NoAsync(bed);

        var five = await bed.StateAsync();
        five.GetProperty("offersEnabled").GetBoolean().ShouldBeFalse();
        five.GetProperty("offersHalted").GetBoolean().ShouldBeTrue();
        five.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        await ForgetDayAsync();
        (await bed.OfferAsync()).ShouldBeNull();

        await bed.PostAsync(Offers + "on");
        var anew = await bed.StateAsync();
        anew.GetProperty("offersHalted").GetBoolean().ShouldBeFalse();
        anew.GetProperty("offerHint").ValueKind.ShouldBe(JsonValueKind.Null);
        (await bed.OfferAsync()).ShouldNotBeNull();
    }

    [Test]
    public async Task Beside_a_waiting_confirmation_there_is_no_offer_and_nothing_is_noted()
    {
        await using var bed = await PromiseBed.StartAsync(peer: true);
        await bed.OfferableAsync("open");
        bed.Bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "x" }));
        var run = await bed.Bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Draft a letter")]);

        (await bed.OfferAsync()).ShouldBeNull();
        (await ReadingBed.CountAsync("promises", "offered_utc IS NOT NULL")).ShouldBe(0);

        var runId = run.GetProperty("id").GetGuid();
        var pendingId = run.GetProperty("pending").EnumerateArray().Single().GetProperty("id").GetGuid();
        await bed.Bed.DecideAndSettleAsync(runId, pendingId, "Decline");
        (await bed.OfferAsync()).ShouldBe("open");
    }

    [Test]
    public async Task A_second_note_of_todays_line_is_accepted_and_writes_nothing()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.OfferableAsync("first", "second");
        var today = (await bed.OfferAsync())!;
        var id = await bed.LineAsync(today);
        var other = await bed.LineAsync(today == "first" ? "second" : "first");
        var noted = await ReadingBed.ScalarAsync<DateTime>("SELECT last_offer_utc AS \"Value\" FROM promise_switches");
        bed.Clock.MoveTo(1, PromiseBed.Morning + TimeSpan.FromHours(1));

        // What a second request does that read the switch before the first one wrote it.
        using var scope = bed.Bed.Factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IPromiseStore>();
        (await store.NoteOfferAsync(bed.OwnerId, id, CancellationToken.None)).ShouldBeTrue();
        (await store.NoteOfferAsync(bed.OwnerId, other, CancellationToken.None)).ShouldBeFalse();

        (await ReadingBed.ScalarAsync<DateTime>("SELECT last_offer_utc AS \"Value\" FROM promise_switches")).ShouldBe(noted);
        (await ReadingBed.CountAsync("promises", "offered_utc IS NOT NULL")).ShouldBe(1);
    }

    private static async Task LastOfferDaysAgoAsync(PromiseBed bed, int days)
    {
        await using var context = TestDatabase.CreateContext();
        var then = bed.Clock.GetUtcNow().UtcDateTime.AddDays(-days);
        await context.Database.ExecuteSqlRawAsync("UPDATE promise_switches SET last_offer_utc = {0}", then);
    }

    private static async Task NoAsync(PromiseBed bed)
    {
        await ForgetDayAsync();
        var matter = (await bed.OfferAsync())!;
        (await bed.AnswerAsync(await bed.LineAsync(matter), "No")).ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>Takes the day limit away, as if the last offer were long ago.</summary>
    private static async Task ForgetDayAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync("UPDATE promise_switches SET last_offer_utc = NULL");
    }
}
