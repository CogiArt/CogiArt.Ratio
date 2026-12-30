// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Habits;

/// <summary>
/// The reading for habits against the real routes and tables: what is sent, what is kept, when it is shown, what the owner's answers do,
/// and that nothing is stored after a deletion, a switch-off or an unclear answer.
/// </summary>
[TestFixture]
[NonParallelizable]
public class HabitApiTests
{
    private const string Habits = "memory_habits";
    private const string Evidence = "memory_habit_evidence";
    private const string Switches = "memory_habit_switches";

    [Test]
    public async Task It_is_off_until_the_owner_turns_it_on_and_no_other_switch_turns_it_on()
    {
        await using var bed = await HabitBed.StartAsync(on: false);
        (await bed.PostAsync(ReadingBed.Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bed.PostAsync("/api/promises/on")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bed.GetAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.SwitchedOff);
        (await bed.ServiceAsync(30)).ShouldBe(ReadingAttempt.SwitchedOff);
        bed.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_habit_waits_unseen_and_is_shown_in_the_owners_language_when_a_later_reading_finds_it_again()
    {
        await using var bed = await HabitBed.StartAsync();
        (await bed.Bed.Client.PutAsJsonAsync("/api/preferences/language", new { language = "de" })).IsSuccessStatusCode.ShouldBeTrue();

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await bed.ShownAsync()).ShouldBeEmpty();
        (await bed.GetAsync()).GetProperty("waiting").GetInt32().ShouldBe(1);
        bed.RequestsOf(HabitInstructions.Guard).Count.ShouldBe(HabitLimits.GuardAsks);
        bed.RequestsOf(HabitInstructions.Translate).ShouldBeEmpty();

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        var habit = (await bed.ShownAsync()).ShouldHaveSingleItem();
        habit.GetProperty("sentence").GetString().ShouldBe(HabitBed.Shown);
        habit.GetProperty("kind").GetString().ShouldBe("Preference");
        habit.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("text").GetString())
            .ShouldBe(["Customer 3 gets 5 percent.", "Customer 2 gets 5 percent.", "Customer 1 gets 5 percent."]);
        bed.RequestsOf(HabitInstructions.Translate).ShouldHaveSingleItem().Message.ShouldBe($"Language: de\n\nSentence: {HabitBed.Sentence}");
        (await bed.GetAsync("/api/memory/waiting")).GetProperty("habits").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task The_search_gets_all_kept_messages_also_from_before_the_switch_but_nothing_pasted_or_heard()
    {
        await using var bed = await HabitBed.StartAsync(on: false);
        await bed.SayAsync([OrchestrationTestBed.Pasted("pasted text")]);
        await bed.SayAsync([OrchestrationTestBed.Speech("typed beside"), new { kind = "Heard", text = "heard text" }]);
        await bed.PostAsync(HabitBed.Base + "/on");

        await bed.ReadAsync();

        bed.RequestsOf(HabitInstructions.Find).ShouldHaveSingleItem().Message.ShouldBe(
            "m001 | day 1 | conversation c001 | Customer 1 gets 5 percent.\n"
            + "m002 | day 1 | conversation c002 | Customer 2 gets 5 percent.\n"
            + "m003 | day 1 | conversation c003 | Customer 3 gets 5 percent.");
    }

    [Test]
    public async Task The_yes_stores_exactly_the_shown_sentence_and_leaves_nothing_of_the_habit()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.ScalarAsync<string>("SELECT text AS \"Value\" FROM memory_items")).ShouldBe(HabitBed.Shown);
        (await ReadingBed.ScalarAsync<string>("SELECT origin_quote AS \"Value\" FROM memory_items")).ShouldBe("Customer 3 gets 5 percent.");
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(0);
        (await bed.GetAsync()).GetProperty("answers").GetProperty("total").GetInt32().ShouldBe(1);
        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_owner_chooses_the_kind_when_none_was_clear_and_may_edit_the_sentence()
    {
        await using var bed = await HabitBed.StartAsync();
        bed.KindAnswer = "no";
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { text = "Meine Fassung.", kind = "Rule", textKind = "Speech" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync("memory_items", "text = 'Meine Fassung.' AND kind = 'Rule' AND origin = 'Proposed'")).ShouldBe(1);
    }

    [Test]
    public async Task A_yes_that_finds_the_same_entry_changes_nothing()
    {
        await using var bed = await HabitBed.StartAsync(messages: 6);
        bed.FindAnswer = HabitBed.Found((HabitBed.Sentence, HabitBed.FirstThree), ("Normally the owner takes off 5 percent.", ["m004", "m005", "m006"]));
        await bed.ReadAsync();
        await bed.ReadAsync();
        var ids = (await bed.ShownAsync()).Select(habit => habit.GetProperty("id").GetGuid()).ToList();
        ids.Count.ShouldBe(2);
        (await bed.PostAsync($"{HabitBed.Base}/{ids[0]}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bed.PostAsync($"{HabitBed.Base}/{ids[1]}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        (await bed.ShownAsync()).ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(ids[1]);
        (await bed.GetAsync()).GetProperty("answers").GetProperty("total").GetInt32().ShouldBe(1);
    }

    [TestCase("NotRight", 1)]
    [TestCase("NotWanted", 0)]
    public async Task After_a_no_only_the_english_sentence_stays_and_the_guard_hears_of_it(string reason, int wrong)
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        (await bed.NoAsync(id, reason)).ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync(Habits, $"sentence = '{HabitBed.Sentence}' AND state = 'Declined' AND shown_sentence IS NULL")).ShouldBe(1);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(0);
        (await bed.GetAsync()).GetProperty("answers").GetProperty("wrong").GetInt32().ShouldBe(wrong);
        bed.GuardAnswer = count => HabitBed.Clear(count).Replace(
            "\"relation\":\"none\",\"item\":null", "\"relation\":\"same\",\"item\":\"i01\"", StringComparison.Ordinal);
        await bed.SayAsync("Customer 4 gets 5 percent.");
        bed.FindAnswer = HabitBed.Found("Normally the owner takes off 5 percent.", "m002", "m003", "m004");
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        bed.RequestsOf(HabitInstructions.Guard)[^1].Message.ShouldContain($"i01 (declined): {HabitBed.Sentence}");
        (await ReadingBed.CountAsync(Habits, "state = 'Waiting'")).ShouldBe(0);
    }

    [Test]
    public async Task Too_private_leaves_no_row_and_stops_the_reading_at_once()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        (await bed.NoAsync(id, "TooPrivate")).ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(0);
        var state = await bed.GetAsync();
        state.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        state.GetProperty("stopped").GetBoolean().ShouldBeTrue();
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.SwitchedOff);
    }

    [Test]
    public async Task The_fourth_not_right_among_the_last_ten_answers_stops_the_reading_and_turning_it_on_forgets_them()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();
        await ReadingBed.ExecuteAsync($"UPDATE {Switches} SET wrong_answers = ARRAY[true,true,false,false,false,false,false,false,true,true]");
        (await bed.NoAsync(id, "NotRight")).ShouldBe(HttpStatusCode.OK);

        var state = await bed.GetAsync();
        state.GetProperty("stopped").GetBoolean().ShouldBeTrue();
        state.GetProperty("answers").GetProperty("total").GetInt32().ShouldBe(HabitLimits.AnswersCounted);
        state.GetProperty("answers").GetProperty("wrong").GetInt32().ShouldBe(HabitLimits.HaltFromWrong);
        await bed.PostAsync(HabitBed.Base + "/on");
        state = await bed.GetAsync();
        state.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        state.GetProperty("stopped").GetBoolean().ShouldBeFalse();
        state.GetProperty("answers").GetProperty("total").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task The_third_not_right_does_not_stop_it()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();
        await ReadingBed.ExecuteAsync($"UPDATE {Switches} SET wrong_answers = ARRAY[true,true]");

        await bed.NoAsync(id, "NotRight");

        (await bed.GetAsync()).GetProperty("enabled").GetBoolean().ShouldBeTrue();
    }

    [TestCase("""{"messages":["none","health","none"],"sentence":"none","relation":"none","item":null}""")]
    [TestCase("""{"messages":["none","none"],"sentence":"none","relation":"none","item":null}""")]
    [TestCase("no")]
    [TestCase(null)]
    public async Task One_answer_of_the_guard_that_is_not_clear_keeps_the_habit_out(string? last)
    {
        await using var bed = await HabitBed.StartAsync();
        var asked = 0;
        bed.GuardAnswer = count => ++asked == HabitLimits.GuardAsks ? last : HabitBed.Clear(count);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        asked.ShouldBe(HabitLimits.GuardAsks);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("notKept").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task A_stored_habit_that_touches_a_forbidden_subject_later_is_removed()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ReadAsync();
        bed.GuardAnswer = count => HabitBed.Clear(count).Replace("[\"none\"", "[\"health\"", StringComparison.Ordinal);

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [TestCase("no")]
    [TestCase("""{"habits":[{"rule":"Normally the owner""")]
    public async Task An_unreadable_search_answer_stores_nothing_and_counts_as_the_reading_of_the_week(string answer)
    {
        await using var bed = await HabitBed.StartAsync();
        bed.FindAnswer = answer;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Failed);

        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        var last = (await bed.GetAsync()).GetProperty("lastReading");
        last.GetProperty("completed").GetBoolean().ShouldBeFalse();
        last.GetProperty("running").GetBoolean().ShouldBeFalse();
        last.GetProperty("messages").GetInt32().ShouldBe(3);
    }

    [Test]
    public async Task A_reading_at_work_is_told_from_one_that_failed()
    {
        await using var bed = await HabitBed.StartAsync();
        JsonElement? during = null;
        bed.During = async _ => during ??= (await bed.GetAsync()).GetProperty("lastReading");

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        during!.Value.GetProperty("running").GetBoolean().ShouldBeTrue();
        during.Value.GetProperty("completed").GetBoolean().ShouldBeFalse();
        var after = (await bed.GetAsync()).GetProperty("lastReading");
        after.GetProperty("running").GetBoolean().ShouldBeFalse();
        after.GetProperty("completed").GetBoolean().ShouldBeTrue();
    }

    [TestCase("""{"habits":[]}""")]
    [TestCase(null)]
    public async Task A_search_answer_cut_at_the_output_cap_counts_as_unreadable_and_not_as_empty(string? answer)
    {
        await using var bed = await HabitBed.StartAsync();
        bed.FindAnswer = answer ?? bed.FindAnswer;
        bed.FindIsCut = true;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Failed);

        bed.Requests.ShouldHaveSingleItem().MaxTokens.ShouldBe(16_000);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("completed").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_reading_after_an_unfinished_one_sends_half_and_drops_no_waiting_habit_for_it()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ReadAsync();
        await FillAsync(bed, 100);
        (bed.FindIsCut, bed.FindAnswer) = (true, HabitBed.Found());
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Failed);
        (await LeftOutAsync(bed)).ShouldBe(0);
        bed.FindIsCut = false;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await LeftOutAsync(bed)).ShouldBe(14);
        (await ReadingBed.CountAsync(Habits, "missed = 0")).ShouldBe(1);
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        (await LeftOutAsync(bed)).ShouldBe(0);
    }

    [Test]
    public async Task What_the_owner_writes_during_a_reading_drops_no_habit_it_finds_again()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ReadAsync();
        await FillAsync(bed, 100);
        var written = false;
        bed.During = async _ =>
        {
            if (!written)
            {
                written = true;
                await bed.SayAsync(new string('b', ReadingLimits.MessageMaxChars));
            }
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        written.ShouldBeTrue();
        (await bed.ShownAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_reading_ended_by_the_switch_is_not_told_as_running_while_its_call_is_still_out()
    {
        await using var bed = await HabitBed.StartAsync();
        JsonElement? answered = null;
        bed.During = async _ => answered = JsonDocument.Parse(
            await (await bed.PostAsync(HabitBed.Base + "/off")).Content.ReadAsStringAsync()).RootElement.GetProperty("lastReading").Clone();

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Cancelled);
        await bed.DuringEndedAsync();

        answered!.Value.GetProperty("running").GetBoolean().ShouldBeFalse();
        answered.Value.GetProperty("completed").GetBoolean().ShouldBeFalse();
    }

    private static async Task<int> LeftOutAsync(HabitBed bed) =>
        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("leftOut").GetInt32();

    [Test]
    public async Task A_shown_card_never_changes_when_a_later_reading_finds_it_again_in_other_words()
    {
        await using var bed = await HabitBed.StartAsync();
        var shown = (await bed.ShowAsync()).GetRawText();
        await bed.SayAsync("Customer 4 gets 5 percent.");
        bed.FindAnswer = HabitBed.Found("Normally the owner takes off 5 percent.", "m001", "m002", "m003", "m004");
        bed.SentenceAnswer = """{"sentence":"Zieht normalerweise 5 Prozent ab."}""";

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await bed.ShownAsync()).ShouldHaveSingleItem().GetRawText().ShouldBe(shown);
        (await ReadingBed.CountAsync(Habits, $"sentence = '{HabitBed.Sentence}'")).ShouldBe(1);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(3);
    }

    [TestCase(null)]
    [TestCase("""{"sentence":"Gewährt normalerweise 10 Prozent."}""")]
    public async Task Without_a_usable_sentence_in_the_owners_language_nothing_is_shown(string? answer)
    {
        await using var bed = await HabitBed.StartAsync();
        bed.SentenceAnswer = answer!;
        await bed.ReadAsync();
        await bed.ReadAsync();
        (await bed.ShownAsync()).ShouldBeEmpty();
        (await ReadingBed.CountAsync(Habits, "state = 'Waiting' AND missed = 0")).ShouldBe(1);

        bed.SentenceAnswer = $$"""{"sentence":"{{HabitBed.Shown}}"}""";
        await bed.ReadAsync();

        (await bed.ShownAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task One_reading_shows_two_at_most_those_with_the_most_evidence_first()
    {
        await using var bed = await HabitBed.StartAsync(messages: 10);
        bed.FindAnswer = HabitBed.Found(
            ("Normally the owner does A.", ["m001", "m002", "m003"]), ("Normally the owner does B.", ["m004", "m005", "m006"]),
            ("Normally the owner does C.", ["m007", "m008", "m009", "m010"]));
        bed.SentenceAnswer = """{"sentence":"Tut es."}""";
        await bed.ReadAsync();

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits, "shown_utc IS NOT NULL")).ShouldBe(HabitLimits.ShownPerReading);
        (await ReadingBed.CountAsync(Habits, "shown_utc IS NOT NULL AND sentence LIKE '%does C.'")).ShouldBe(1);
        (await ReadingBed.CountAsync(Habits, "shown_utc IS NULL")).ShouldBe(1);
    }

    [Test]
    public async Task A_reading_without_room_for_all_the_evidence_of_a_habit_does_not_count_it_as_missed()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ReadAsync();
        bed.FindAnswer = HabitBed.Found();
        await bed.ReadAsync();
        (await ReadingBed.CountAsync(Habits, "missed = 1")).ShouldBe(1);

        await FillAsync(bed, 440);
        await bed.ReadAsync();
        (await ReadingBed.CountAsync(Habits, "missed = 1")).ShouldBe(1);
        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("leftOut").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task A_second_miss_in_a_row_removes_the_habit_and_a_find_between_starts_anew()
    {
        await using var bed = await HabitBed.StartAsync();
        bed.SentenceAnswer = "not shown";
        await bed.ReadAsync();
        bed.FindAnswer = HabitBed.Found();
        await bed.ReadAsync();
        bed.FindAnswer = HabitBed.Found(HabitBed.Sentence, HabitBed.FirstThree);
        await bed.ReadAsync();
        bed.FindAnswer = HabitBed.Found();
        await bed.ReadAsync();
        (await ReadingBed.CountAsync(Habits, "missed = 1")).ShouldBe(1);

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [TestCase(HabitInstructions.Find)]
    [TestCase(HabitInstructions.Guard)]
    public async Task A_conversation_deleted_during_a_call_keeps_the_habit_out(string during)
    {
        await using var bed = await HabitBed.StartAsync(messages: 2);
        var runId = await bed.SayAsync("Customer 3 gets 5 percent.");
        bed.During = request => request.SystemPrompt == during ? bed.DeleteConversationAsync(runId) : Task.CompletedTask;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("conversation_runs")).ShouldBe(2);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        bed.RequestsOf(HabitInstructions.Guard).Count.ShouldBe(during == HabitInstructions.Guard ? 1 : 0);
    }

    [Test]
    public async Task A_conversation_deleted_between_the_last_answer_and_the_saving_keeps_the_habit_out()
    {
        await using var bed = await HabitBed.StartAsync(messages: 2);
        var runId = await bed.SayAsync("Customer 3 gets 5 percent.");
        var asked = 0;
        bed.During = request => request.SystemPrompt == HabitInstructions.Guard && ++asked == HabitLimits.GuardAsks
            ? bed.DeleteConversationAsync(runId)
            : Task.CompletedTask;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        asked.ShouldBe(HabitLimits.GuardAsks);
        (await ReadingBed.CountAsync("conversation_runs")).ShouldBe(2);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [TestCase("off")]
    [TestCase("off and on")]
    [TestCase("delete all")]
    [TestCase("another model")]
    public async Task A_change_during_the_search_ends_the_reading_and_nothing_is_stored(string change)
    {
        await using var bed = await HabitBed.StartAsync();
        bed.During = async _ =>
        {
            switch (change)
            {
                case "off":
                    await bed.PostAsync(HabitBed.Base + "/off");
                    break;
                case "off and on":
                    await ReadingBed.ExecuteAsync($"UPDATE {Switches} SET since_utc = since_utc + interval '1 second'");
                    break;
                case "delete all":
                    await bed.Bed.Client.DeleteAsync(HabitBed.Base);
                    break;
                default:
                    bed.Llm.ResolvedModelId = "other-model";
                    break;
            }
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Cancelled);

        bed.Requests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [Test]
    public async Task What_the_owner_answered_while_a_reading_was_at_work_stays_answered()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();
        HttpStatusCode? answered = null;
        bed.During = async request =>
        {
            if (request.SystemPrompt == HabitInstructions.Find)
            {
                answered = await bed.NoAsync(id, "NotWanted");
            }
        };
        bed.GuardAnswer = _ => null;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        answered.ShouldBe(HttpStatusCode.OK);
        (await ReadingBed.CountAsync(Habits, "state = 'Declined'")).ShouldBe(1);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(1);
    }

    [Test]
    public async Task A_waiting_habit_goes_with_its_conversations_once_less_than_two_messages_are_left()
    {
        await using var bed = await HabitBed.StartAsync(messages: 1);
        var second = await bed.SayAsync("Customer 2 gets 5 percent.");
        var third = await bed.SayAsync("Customer 3 gets 5 percent.");
        await bed.ShowAsync();

        await bed.DeleteConversationAsync(third);
        (await bed.ShownAsync()).ShouldHaveSingleItem().GetProperty("messages").GetArrayLength().ShouldBe(2);

        await bed.DeleteConversationAsync(second);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(0);
    }

    [Test]
    public async Task A_renewed_habit_takes_sentence_and_evidence_of_the_later_reading()
    {
        await using var bed = await HabitBed.StartAsync(messages: 5);
        await bed.ReadAsync();
        bed.FindAnswer = HabitBed.Found("Normally the owner grants 5 percent to everybody.", "m002", "m003", "m004", "m005");

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits, "sentence LIKE '%to everybody.'")).ShouldBe(1);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(1);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(4);
    }

    [Test]
    public async Task The_guard_gets_preferences_rules_and_projects_but_nothing_pasted_and_no_decision()
    {
        await using var bed = await HabitBed.StartAsync();
        foreach (var (kind, origin) in new[]
        {
            ("Preference", "Proposed"), ("Rule", "Proposed"), ("Project", "Proposed"), ("Decision", "Proposed"), ("Rule", "PastedByCommand"),
        })
        {
            await ReadingBed.ExecuteAsync(
                "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, created_utc, changed_utc, review_utc, keywords, is_owner_fact) "
                + $"VALUES (gen_random_uuid(), {bed.OwnerId}, '{kind}', '{kind} {origin}', 'q', '{origin}', 'Active', now(), now(), now(), ARRAY['x'], false)");
        }

        await ReadingBed.ExecuteAsync(
            "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, created_utc, changed_utc, review_utc, keywords, is_owner_fact) "
            + $"VALUES (gen_random_uuid(), {bed.OwnerId}, 'Preference', 'A fact', 'q', 'Proposed', 'Active', now(), now(), now(), ARRAY[]::text[], true)");

        await bed.ReadAsync();

        var entries = bed.RequestsOf(HabitInstructions.Guard)[0].Message.Split("Stored entries:\n")[1].Split('\n');
        entries.Select(entry => entry.Split("): ")[1]).ShouldBe(["Preference Proposed", "Rule Proposed", "Project Proposed"], ignoreOrder: true);
    }

    [Test]
    public async Task Deleting_all_takes_the_declined_ones_too_and_leaves_the_switch()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();
        await bed.NoAsync(id, "NotWanted");
        (await ReadingBed.CountAsync(Habits)).ShouldBe(1);

        (await bed.Bed.Client.DeleteAsync(HabitBed.Base)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await bed.GetAsync()).GetProperty("enabled").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task A_declined_habit_goes_after_its_time_and_not_before()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.NoAsync((await bed.ShowAsync()).GetProperty("id").GetGuid(), "NotWanted");

        await ReadingBed.ExecuteAsync($"UPDATE {Habits} SET declined_utc = now() - interval '91 days'");
        await bed.Runner.PurgeAsync(CancellationToken.None);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(1);

        await ReadingBed.ExecuteAsync($"UPDATE {Habits} SET declined_utc = now() - interval '93 days'");
        await bed.Runner.PurgeAsync(CancellationToken.None);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [Test]
    public async Task The_consent_and_the_habits_of_an_earlier_owner_do_not_count_and_go()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ShowAsync();
        await ReadingBed.ExecuteAsync("UPDATE owner_account SET created_utc = created_utc + interval '1 day'");

        var state = await bed.GetAsync();
        state.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        state.GetProperty("habits").GetArrayLength().ShouldBe(0);
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.SwitchedOff);
        await bed.Runner.PurgeAsync(CancellationToken.None);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
        (await ReadingBed.CountAsync(Switches)).ShouldBe(0);
    }

    [Test]
    public async Task The_service_reads_from_twenty_new_messages_on_and_not_again_within_seven_days()
    {
        await using var bed = await HabitBed.StartAsync(messages: HabitLimits.NewMessagesToRead - 1);
        (await bed.ServiceAsync(1)).ShouldBe(ReadingAttempt.NotDue);
        await bed.SayAsync("The twentieth message.");

        (await bed.ServiceAsync(2)).ShouldBe(ReadingAttempt.Completed);

        for (var number = 0; number < HabitLimits.NewMessagesToRead; number++)
        {
            await bed.SayAsync($"New message {number}.");
        }

        (await bed.ServiceAsync(8)).ShouldBe(ReadingAttempt.NotDue);
        (await bed.ServiceAsync(10)).ShouldBe(ReadingAttempt.Completed);
        bed.RequestsOf(HabitInstructions.Find).Count.ShouldBe(2);
    }

    [Test]
    public async Task The_reading_for_long_turns_still_reads_every_message_after_a_reading_for_habits()
    {
        await using var bed = await HabitBed.StartAsync(messages: 0);
        await bed.PostAsync(ReadingBed.Base + "/on");
        await bed.SayAsync("The tax return is due in March.");
        await bed.SayAsync("Another one.");

        await bed.ReadAsync();
        (await ReadingBed.CountAsync("memory_readings")).ShouldBe(0);
        var weekly = bed.Bed.Factory.Services.GetRequiredService<LongTurnReadingRunner>();
        (await weekly.RunAsync(bed.OwnerId, CancellationToken.None)).ShouldBe(ReadingAttempt.Completed);

        bed.Llm.ReadingRequests[0].Message.Split('\n').Length.ShouldBe(2);
    }

    [Test]
    public async Task A_waiting_or_shown_habit_never_reaches_an_answer_or_the_memory_pass()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ShowAsync();
        bed.Bed.Llm.Requests.Clear();
        bed.Llm.Requests.Clear();

        await bed.SayAsync("What do you know about my discounts?");

        bed.Bed.Llm.Requests.ShouldNotBeEmpty();
        bed.Llm.Requests.ShouldNotBeEmpty();
        (bed.Bed.Llm.AllText + bed.Llm.AllText).ShouldNotContain("grants 5 percent");
        (bed.Bed.Llm.AllText + bed.Llm.AllText).ShouldNotContain(HabitBed.Shown);
    }

    [TestCase("Normally the owner grants 5 percent.")]
    [TestCase("normally  the owner GRANTS 5 percent.")]
    public async Task A_declined_sentence_does_not_come_back_even_when_the_guard_would_let_it_pass(string again)
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.NoAsync((await bed.ShowAsync()).GetProperty("id").GetGuid(), "NotWanted");
        await bed.SayAsync("Customer 4 gets 5 percent.");
        bed.FindAnswer = HabitBed.Found(again, "m002", "m003", "m004");
        var before = bed.RequestsOf(HabitInstructions.Guard).Count;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.RequestsOf(HabitInstructions.Guard).Count.ShouldBe(before);
        (await ReadingBed.CountAsync(Habits, "state = 'Waiting'")).ShouldBe(0);
    }

    [Test]
    public async Task The_fourth_not_right_counts_also_while_the_owner_has_switched_it_off()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();
        await ReadingBed.ExecuteAsync($"UPDATE {Switches} SET wrong_answers = ARRAY[true,true,true]");
        await bed.PostAsync(HabitBed.Base + "/off");

        await bed.NoAsync(id, "NotRight");

        (await bed.GetAsync()).GetProperty("stopped").GetBoolean().ShouldBeTrue();
        await bed.PostAsync(HabitBed.Base + "/on");
        (await bed.GetAsync()).GetProperty("answers").GetProperty("total").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task A_waiting_habit_that_no_longer_fits_into_a_reading_makes_room_for_the_same_one_on_new_messages()
    {
        await using var bed = await HabitBed.StartAsync(messages: 0);
        var first = await bed.SayAsync("Customer 1 gets 5 percent.");
        await bed.SayAsync("Customer 2 gets 5 percent.");
        await bed.SayAsync("Customer 3 gets 5 percent.");
        await bed.ReadAsync();
        await FillAsync(bed, 495);
        bed.FindAnswer = HabitBed.Found(HabitBed.Sentence, HabitBed.FirstThree);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("leftOut").GetInt32().ShouldBe(3);
        (await ReadingBed.CountAsync(Habits, "state = 'Waiting' AND shown_utc IS NULL")).ShouldBe(1);
        (await ReadingBed.CountAsync(Evidence)).ShouldBe(3);
        (await ReadingBed.CountAsync(Evidence, $"run_id = '{first}'")).ShouldBe(0);
        bed.RequestsOf(HabitInstructions.Guard)[^1].Message.ShouldNotContain("(waiting)");
    }

    [Test]
    public async Task A_shown_habit_waits_for_the_answer_even_when_it_is_not_named_any_more()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ShowAsync();
        bed.FindAnswer = HabitBed.Found();

        for (var reading = 0; reading <= HabitLimits.MissedToFall; reading++)
        {
            (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        }

        (await bed.ShownAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task After_an_unclear_answer_a_stored_habit_stays_as_it_was_and_unseen()
    {
        await using var bed = await HabitBed.StartAsync();
        await bed.ReadAsync();
        bed.GuardAnswer = _ => null;
        bed.FindAnswer = HabitBed.Found("Normally the owner says something else.", HabitBed.FirstThree);

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits, $"sentence = '{HabitBed.Sentence}' AND shown_utc IS NULL AND missed = 0")).ShouldBe(1);
    }

    [Test]
    public async Task After_twenty_five_minutes_no_further_call_is_sent()
    {
        await using var bed = await HabitBed.StartAsync();
        bed.During = request =>
        {
            bed.Clock.MoveTo(0, DateTime.UtcNow.TimeOfDay + TimeSpan.FromMinutes(HabitLimits.ReadingMaxMinutes + 1));
            return Task.CompletedTask;
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [Test]
    public async Task One_reading_adds_ten_new_habits_at_most()
    {
        await using var bed = await HabitBed.StartAsync();
        bed.FindAnswer = HabitBed.Found(Enumerable.Range(0, HabitLimits.NewPerReading + 2)
            .Select(number => ($"Normally the owner does {(char)('A' + number)}.", HabitBed.FirstThree)).ToArray());

        await bed.ReadAsync();

        (await ReadingBed.CountAsync(Habits)).ShouldBe(HabitLimits.NewPerReading);
        (await bed.GetAsync()).GetProperty("lastReading").GetProperty("notKept").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task Switched_off_during_the_last_call_nothing_is_stored()
    {
        await using var bed = await HabitBed.StartAsync();
        var asked = 0;
        bed.During = request => request.SystemPrompt == HabitInstructions.Guard && ++asked == HabitLimits.GuardAsks
            ? ReadingBed.ExecuteAsync($"UPDATE {Switches} SET since_utc = NULL")
            : Task.CompletedTask;

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Cancelled);

        asked.ShouldBe(HabitLimits.GuardAsks);
        (await ReadingBed.CountAsync(Habits)).ShouldBe(0);
    }

    [Test]
    public async Task A_pasted_edit_is_marked_as_pasted_and_a_decision_is_no_habit()
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { kind = "Decision", keywords = new[] { "x" } }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bed.PostAsync($"{HabitBed.Base}/{id}/yes", new { text = "From elsewhere.", textKind = "Pasted" }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync("memory_items", "origin = 'PastedByCommand'")).ShouldBe(1);
    }

    [Test]
    public async Task A_failed_reading_counts_for_the_seven_days_of_the_service()
    {
        await using var bed = await HabitBed.StartAsync(messages: HabitLimits.NewMessagesToRead);
        bed.FindAnswer = "no";

        (await bed.ServiceAsync(1)).ShouldBe(ReadingAttempt.Failed);
        (await bed.ServiceAsync(3)).ShouldBe(ReadingAttempt.NotDue);
        (await bed.ServiceAsync(9)).ShouldBe(ReadingAttempt.Failed);

        bed.Requests.Count.ShouldBe(2);
    }

    /// <summary>Fills a reading but for the given rest: 21 of the longest messages and one of the length.</summary>
    private static async Task FillAsync(HabitBed bed, int last)
    {
        for (var number = 0; number < HabitLimits.MessagesMaxChars / ReadingLimits.MessageMaxChars; number++)
        {
            await bed.SayAsync(new string('a', ReadingLimits.MessageMaxChars));
        }

        await bed.SayAsync(new string('a', last));
    }

    [TestCase("{}")]
    [TestCase("""{"reason":"Other"}""")]
    [TestCase("""{"reason":7}""")]
    public async Task A_no_needs_a_known_reason(string body)
    {
        await using var bed = await HabitBed.StartAsync();
        var id = (await bed.ShowAsync()).GetProperty("id").GetGuid();

        var response = await bed.Bed.Client.PostAsync(
            $"{HabitBed.Base}/{id}/no", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bed.ShownAsync()).ShouldHaveSingleItem();
    }
}
