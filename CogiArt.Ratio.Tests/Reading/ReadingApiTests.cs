// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Memory;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>
/// The weekly reading end to end with a scripted model: off by default and no call then, the guess and the owner's answers, what the
/// second question is given, failing closed, never in the way of a message, deletion, switching, restart and the logs.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReadingApiTests
{
    private const string Sentence = "Die Steuererklärung muss ich noch machen.";
    private const string Matter = "Steuererklärung";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task It_is_off_by_default_and_calls_nothing_then()
    {
        await using var bed = await ReadingBed.StartAsync(on: false);
        await bed.SayAsync(Sentence);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.SwitchedOff);

        bed.Requests.ShouldBeEmpty();
        var state = await bed.GetAsync(ReadingBed.Base);
        state.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        state.GetProperty("timeZone").GetString().ShouldBe(TimeZoneInfo.Utc.Id);
        state.GetProperty("sinceUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        state.GetProperty("receiver").GetProperty("model").GetString().ShouldBe(ScriptedLlm.ModelId);
        (await ReadingBed.CountAsync("memory_readings")).ShouldBe(0);
    }

    [Test]
    public async Task Only_messages_after_the_beginning_are_sent_and_off_and_on_sets_a_new_one()
    {
        await using var bed = await ReadingBed.StartAsync(on: false);
        await bed.SayAsync("before the switch");
        await bed.PostAsync(ReadingBed.Base + "/on");
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.NothingToRead);
        await bed.SayAsync("after the switch");
        var since = (await bed.GetAsync(ReadingBed.Base)).GetProperty("sinceUtc").GetDateTime();
        await bed.PostAsync(ReadingBed.Base + "/on");
        (await bed.GetAsync(ReadingBed.Base)).GetProperty("sinceUtc").GetDateTime().ShouldBe(since);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        bed.Requests.ShouldHaveSingleItem().Message.ShouldBe("m001 | after the switch");
        bed.Requests[0].AvailableFunctions.ShouldBeEmpty();
        bed.Requests[0].ConversationHistory.ShouldBeEmpty();
        bed.Requests[0].MaxTokens.ShouldBe(ReadingLimits.LongTurnMaxOutputTokens);

        await bed.PostAsync(ReadingBed.Base + "/off");
        await bed.SayAsync("while off");
        await bed.PostAsync(ReadingBed.Base + "/on");
        await ReadingBed.AgeReadingsAsync();
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.NothingToRead);
    }

    [Test]
    public async Task A_completed_reading_waits_seven_days_and_reads_only_what_came_after_it()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync("first");
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        await bed.SayAsync("second");

        (await bed.ServiceAsync(6)).ShouldBe(ReadingAttempt.NotDue);
        (await bed.ServiceAsync(8)).ShouldBe(ReadingAttempt.Completed);

        bed.Requests[^1].Message.ShouldBe("m001 | second");
    }

    [Test]
    public async Task A_guess_is_shown_with_its_message_and_yes_makes_a_project()
    {
        await using var bed = await ReadingBed.StartAsync();
        var runId = await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, "Steuererklärung der Firma")));

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        var guess = (await bed.GuessesAsync()).ShouldHaveSingleItem();
        guess.GetProperty("matter").GetString().ShouldBe("Steuererklärung der Firma");
        guess.GetProperty("turn").GetString().ShouldBe("Year");
        guess.GetProperty("message").GetString().ShouldBe(Sentence);
        guess.GetProperty("runId").GetGuid().ShouldBe(runId);
        guess.GetProperty("conversationId").GetGuid().ShouldBe(runId);
        (await bed.GetAsync("/api/memory/waiting")).GetProperty("guesses").GetInt32().ShouldBe(1);
        (await ReadingBed.CountAsync("memory_items")).ShouldBe(0);
        var state = await bed.GetAsync(ReadingBed.Base);
        state.GetProperty("lastReading").GetProperty("stored").GetInt32().ShouldBe(1);
        state.GetProperty("lastReading").GetProperty("outcome").GetString().ShouldBe("Completed");

        var id = guess.GetProperty("id").GetGuid();
        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/yes", new { month = 13 })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var yes = await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/yes", new { month = 3 });
        yes.StatusCode.ShouldBe(HttpStatusCode.OK, await yes.Content.ReadAsStringAsync());

        var item = (await bed.GetAsync("/api/memory")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("kind").GetString().ShouldBe(nameof(MemoryKind.Project));
        item.GetProperty("text").GetString().ShouldBe("Every year: Steuererklärung der Firma, in March");
        item.GetProperty("originQuote").GetString().ShouldBe(Sentence);
        item.GetProperty("keywords").EnumerateArray().Select(keyword => keyword.GetString())
            .ShouldBe(["Steuererklärung der Firma", "Steuererklärung", "Firma"]);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_guess_evidence")).ShouldBe(0);
        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/yes", new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("Speech", "Proposed")]
    [TestCase(null, "PastedByCommand")]
    public async Task An_edited_matter_counts_as_pasted_unless_the_owner_typed_it(string? textKind, string origin)
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        var id = (await bed.GuessesAsync())[0].GetProperty("id").GetGuid();

        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/yes", new { matter = "Bilanz", textKind })).StatusCode.ShouldBe(HttpStatusCode.OK);

        var item = (await bed.GetAsync("/api/memory")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        item.GetProperty("text").GetString().ShouldBe("Every year: Bilanz");
        item.GetProperty("origin").GetString().ShouldBe(origin);
    }

    [Test]
    public async Task A_declined_matter_does_not_come_back()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        var id = (await bed.GuessesAsync())[0].GetProperty("id").GetGuid();

        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/no")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bed.GuessesAsync()).ShouldBeEmpty();
        (await ReadingBed.CountAsync("memory_guesses", "state = 'Declined'")).ShouldBe(1);
        (await ReadingBed.CountAsync("memory_guess_evidence")).ShouldBe(0);
        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("Again the tax return.");
        bed.Script(ReadingBed.Matters((1, Matter.ToUpperInvariant())));
        bed.Requests.Clear();
        await bed.ReadAsync();
        bed.SecondRequests.ShouldBeEmpty();
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(1);
        (await ReadingBed.ScalarAsync<int>("SELECT blocked_same AS \"Value\" FROM memory_readings ORDER BY started_utc DESC LIMIT 1")).ShouldBe(1);

        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("The tax papers.");
        bed.Script(ReadingBed.Matters((1, "Tax")));
        await bed.ReadAsync();
        bed.SecondRequests.ShouldHaveSingleItem().Message.ShouldContain("(declined): Every year: " + Matter);
    }

    [Test]
    public async Task The_second_question_gets_only_active_projects_and_guesses()
    {
        await using var bed = await ReadingBed.StartAsync();
        await SeedAsync(bed, "Own project.", MemoryKind.Project, MemoryItemOrigin.Proposed);
        await SeedAsync(bed, "Pasted project.", MemoryKind.Project, MemoryItemOrigin.PastedByCommand);
        await SeedAsync(bed, "A preference.", MemoryKind.Preference, MemoryItemOrigin.Proposed);
        await SeedAsync(bed, "A rule.", MemoryKind.Rule, MemoryItemOrigin.Proposed);
        await SeedAsync(bed, "A decision.", MemoryKind.Decision, MemoryItemOrigin.Proposed);
        await SeedAsync(bed, "A fact project.", MemoryKind.Project, MemoryItemOrigin.Proposed, ownerFact: true);
        await SeedAsync(bed, "Withdrawn project.", MemoryKind.Project, MemoryItemOrigin.Proposed, MemoryItemStatus.Withdrawn);
        await bed.SayAsync(Sentence);
        await bed.SayAsync("Und die Vignette.");
        bed.Script(ReadingBed.Matters((1, "Vignette"), (2, Matter)));

        await bed.ReadAsync();

        var questions = bed.SecondRequests.Select(request => request.Message).ToList();
        questions.Count.ShouldBe(2);
        questions[0].ShouldEndWith("Stored entries:\ni01 (active): Own project.");
        questions[1].ShouldEndWith("Stored entries:\ni01 (waiting): Every year: Vignette\ni02 (active): Own project.");
        questions[0].ShouldStartWith("Sentence: Every year: Vignette\n\nMessages:\n1. Und die Vignette.\n\n");
        bed.SecondRequests[0].MaxTokens.ShouldBe(ReadingLimits.SecondMaxOutputTokens);
    }

    [Test]
    public async Task No_candidate_means_no_second_call()
    {
        await using var bed = await ReadingBed.StartAsync();
        await SeedAsync(bed, "Own project.", MemoryKind.Project, MemoryItemOrigin.Proposed);
        await bed.SayAsync(Sentence);

        await bed.ReadAsync();

        bed.Requests.ShouldHaveSingleItem().Message.ShouldNotContain("Own project.");
    }

    [Test]
    public async Task At_most_ten_candidates_get_the_second_question_and_two_guesses_are_shown()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters(Enumerable.Range(1, 12).Select(number => (1, "Matter " + number)).ToArray()));

        await bed.ReadAsync();

        bed.SecondRequests.Count.ShouldBe(ReadingLimits.CandidatesPerReading);
        (await ReadingBed.ScalarAsync<int>("SELECT over_candidate_limit AS \"Value\" FROM memory_readings")).ShouldBe(2);
        var shown = await bed.GuessesAsync();
        shown.Count.ShouldBe(2);
        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{shown[0].GetProperty("id").GetGuid()}/no")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.Runner.TidyAsync(bed.OwnerId, CancellationToken.None);
        (await bed.GuessesAsync()).Count.ShouldBe(1);
        var counts = (await bed.GetAsync(ReadingBed.Base)).GetProperty("counts");
        counts.GetProperty("waiting").GetInt32().ShouldBe(8);
        counts.GetProperty("declined").GetInt32().ShouldBe(1);

        await ReadingBed.ExecuteAsync("UPDATE memory_long_turn_switches SET released_utc = ARRAY[now() - interval '8 days']");
        await bed.Runner.TidyAsync(bed.OwnerId, CancellationToken.None);
        (await bed.GuessesAsync()).Count.ShouldBe(3);
    }

    [TestCase("""{"messages":["health"],"sentence":"none","relation":"none","item":null}""", "blocked_subject")]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"same","item":"i01"}""", "blocked_same")]
    [TestCase("""{"messages":["none"],"sentence":"none","relation":"against","item":"i01"}""", "blocked_against")]
    [TestCase("not sure", "blocked_unclear")]
    public async Task A_blocked_candidate_is_only_counted(string second, string column)
    {
        await using var bed = await ReadingBed.StartAsync();
        await SeedAsync(bed, "Own project.", MemoryKind.Project, MemoryItemOrigin.Proposed);
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)), second);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await ReadingBed.ScalarAsync<int>($"SELECT {column} AS \"Value\" FROM memory_readings")).ShouldBe(1);
    }

    [TestCase("malformed")]
    [TestCase("cut")]
    [TestCase("failed")]
    [TestCase("thrown")]
    public async Task A_broken_first_answer_fails_the_reading_and_its_messages_come_along_after_seven_days(string broken)
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Llm.ReadingStep = (_, _) => Task.FromResult(Broken(broken, ReadingBed.Matters((1, Matter))));

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Failed);

        (await ReadingBed.CountAsync("memory_readings", "outcome = 'Failed' AND stored = 0")).ShouldBe(1);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await bed.ServiceAsync(2)).ShouldBe(ReadingAttempt.NotDue);
        bed.Script(ReadingBed.NoMatter);
        bed.Requests.Clear();
        (await bed.ServiceAsync(8)).ShouldBe(ReadingAttempt.Completed);
        bed.Requests.ShouldHaveSingleItem().Message.ShouldContain(Sentence);
    }

    [TestCase("cut")]
    [TestCase("failed")]
    [TestCase("thrown")]
    public async Task A_broken_second_answer_stores_nothing_of_that_candidate(string broken)
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Llm.ReadingStep = (request, _) => Task.FromResult(request.SystemPrompt == ReadingInstructions.LongTurns
            ? ScriptedLlm.Text(ReadingBed.Matters((1, Matter)))
            : Broken(broken, ReadingBed.Clear));

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_readings", "blocked_unclear = 1")).ShouldBe(1);
    }

    [Test]
    public async Task A_message_during_a_reading_is_answered_at_once_and_switching_off_cancels_it()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var (entered, _) = Hang(bed);
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);

        var during = await bed.Bed.RunAsync("Are you there?");

        during.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered));
        reading.IsCompleted.ShouldBeFalse();
        (await bed.PostAsync(ReadingBed.Base + "/off")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Cancelled);
        (await ReadingBed.CountAsync("memory_readings", "outcome = 'Cancelled'")).ShouldBe(1);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task Off_and_on_during_a_reading_stores_nothing_of_it()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var (entered, release) = Hang(bed, secondOnly: true);
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);

        await ReadingBed.ExecuteAsync("UPDATE memory_long_turn_switches SET long_turns_since_utc = now()");
        release.SetResult(ScriptedLlm.Text(ReadingBed.Clear));

        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Cancelled);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task A_conversation_deleted_between_answer_and_storing_leaves_nothing()
    {
        await using var bed = await ReadingBed.StartAsync();
        var conversation = await bed.SayAsync(Sentence);
        var (entered, release) = Hang(bed, secondOnly: true);
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);

        (await bed.Bed.Client.DeleteAsync($"/api/conversations/{conversation}")).IsSuccessStatusCode.ShouldBeTrue();
        release.SetResult(ScriptedLlm.Text(ReadingBed.Clear));

        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Completed);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_readings", "evidence_gone = 1 AND stored = 0")).ShouldBe(1);
    }

    [TestCase(new[] { 3 }, "m001 | note 5\nm002 | note 4\nm003 | note 2\nm004 | note 1")]
    [TestCase(new[] { 1, 2, 3, 4, 5 }, null)]
    public async Task A_conversation_deleted_after_the_first_batch_is_not_sent_with_the_second(int[] deleted, string? second)
    {
        await using var bed = await ReadingBed.StartAsync();
        var store = bed.Bed.Factory.Services.GetRequiredService<OrchestrationRunStore>();
        var conversations = RestoreNotes(bed, store, 45);
        bed.Llm.ReadingStep = (_, _) =>
        {
            foreach (var number in deleted)
            {
                store.Remove(bed.OwnerId, conversations[number - 1]);
            }

            return Task.FromResult(ScriptedLlm.Text(ReadingBed.NoMatter));
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.Count.ShouldBe(second is null ? 1 : 2);
        if (second is not null)
        {
            bed.Requests[1].Message.ShouldBe(second);
        }

        var sent = 45 - deleted.Length;
        (await ReadingBed.CountAsync("memory_readings", $"messages = {sent} AND calls = {bed.Requests.Count}")).ShouldBe(1);
    }

    [Test]
    public async Task A_conversation_deleted_between_naming_and_the_second_question_is_not_sent_again()
    {
        await using var bed = await ReadingBed.StartAsync();
        var conversation = await bed.SayAsync(Sentence);
        var (entered, release) = Hang(bed);
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);

        (await bed.Bed.Client.DeleteAsync($"/api/conversations/{conversation}")).IsSuccessStatusCode.ShouldBeTrue();
        release.SetResult(ScriptedLlm.Text(ReadingBed.Matters((1, Matter))));

        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Completed);
        bed.SecondRequests.ShouldBeEmpty();
        (await ReadingBed.CountAsync("memory_readings", "evidence_gone = 1 AND calls = 1 AND stored = 0")).ShouldBe(1);
    }

    [Test]
    public async Task A_matter_of_a_deleted_conversation_is_no_entry_of_a_later_second_question()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var newest = await bed.SayAsync("Und die Vignette.");
        bed.Llm.ReadingStep = async (request, _) =>
        {
            if (request.SystemPrompt == ReadingInstructions.LongTurns)
            {
                return ScriptedLlm.Text(ReadingBed.Matters((1, "Vignette"), (2, Matter)));
            }

            if (bed.SecondRequests.Count == 1)
            {
                (await bed.Bed.Client.DeleteAsync($"/api/conversations/{newest}")).IsSuccessStatusCode.ShouldBeTrue();
            }

            return ScriptedLlm.Text(ReadingBed.Clear);
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.SecondRequests.Count.ShouldBe(2);
        bed.SecondRequests[1].Message.ShouldNotContain("Vignette");
        (await ReadingBed.CountAsync("memory_readings", "evidence_gone = 1 AND stored = 1")).ShouldBe(1);
    }

    [Test]
    public async Task The_item_of_a_longer_turn_reads_every_few_years_and_the_question_keeps_the_measured_word()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)).Replace("\"Year\"", "\"Longer\""));
        await bed.ReadAsync();
        var id = (await bed.GuessesAsync())[0].GetProperty("id").GetGuid();

        (await bed.PostAsync($"{ReadingBed.Base}/guesses/{id}/yes", new { month = 3 })).StatusCode.ShouldBe(HttpStatusCode.OK);

        bed.SecondRequests.ShouldHaveSingleItem().Message.ShouldStartWith("Sentence: Every longer: " + Matter + "\n");
        (await bed.GetAsync("/api/memory")).GetProperty("items").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("text").GetString().ShouldBe($"Every few years: {Matter}, in March");
    }

    [Test]
    public async Task Delete_all_during_a_reading_stores_nothing_and_takes_the_declined_ones()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter), (1, "Vignette")));
        await bed.ReadAsync();
        await bed.PostAsync($"{ReadingBed.Base}/guesses/{(await bed.GuessesAsync())[0].GetProperty("id").GetGuid()}/no");
        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("Und der Service.");
        var (entered, _) = Hang(bed);
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);

        (await bed.Bed.Client.DeleteAsync(ReadingBed.Base + "/guesses")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Cancelled);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_guess_evidence")).ShouldBe(0);
    }

    [TestCase("by hand")]
    [TestCase("by expiry")]
    [TestCase("any other way")]
    public async Task Evidence_goes_with_its_run_and_takes_the_waiting_guess(string way)
    {
        await using var bed = await ReadingBed.StartAsync();
        var conversation = await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        (await ReadingBed.CountAsync("memory_guess_evidence")).ShouldBe(1);

        switch (way)
        {
            case "by hand":
                (await bed.Bed.Client.DeleteAsync($"/api/conversations/{conversation}")).IsSuccessStatusCode.ShouldBeTrue();
                break;
            case "by expiry":
                await ReadingBed.ExecuteAsync("UPDATE conversation_runs SET last_message_utc = now() - interval '9000 hours'");
                await bed.Bed.RestartAsync();
                var archive = bed.Bed.Factory.Services.GetRequiredService<IConversationArchive>();
                (await archive.DeleteExpiredAsync(CancellationToken.None)).ShouldBeTrue();
                break;
            default:
                await ReadingBed.ExecuteAsync("DELETE FROM conversation_runs");
                break;
        }

        (await ReadingBed.CountAsync("conversation_runs")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_guess_evidence")).ShouldBe(0);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task A_declined_guess_expires_after_the_longer_of_retention_and_92_days()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        await bed.PostAsync($"{ReadingBed.Base}/guesses/{(await bed.GuessesAsync())[0].GetProperty("id").GetGuid()}/no");

        await ReadingBed.ExecuteAsync("UPDATE memory_guesses SET declined_utc = now() - interval '91 days'");
        await bed.Runner.PurgeAsync(CancellationToken.None);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(1);

        await ReadingBed.ExecuteAsync("UPDATE memory_guesses SET declined_utc = now() - interval '400 days'");
        await bed.Runner.PurgeAsync(CancellationToken.None);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task A_reading_cut_off_by_a_restart_is_interrupted_and_counts_for_the_seven_days()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        await ReadingBed.ExecuteAsync(
            "INSERT INTO memory_readings (id, owner_id, started_utc, seconds, messages, characters, left_out_by_limit, calls, named, "
            + "discarded_invalid, over_candidate_limit, blocked_subject, blocked_unclear, blocked_same, blocked_against, evidence_gone, "
            + $"stored, input_tokens, output_tokens, outcome) VALUES (gen_random_uuid(), {bed.OwnerId}, now(), 0, 1, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 'Running')");

        await bed.Bed.RestartAsync();

        (await ReadingBed.CountAsync("memory_readings", "outcome = 'Interrupted'")).ShouldBe(1);
        (await bed.ServiceAsync(2)).ShouldBe(ReadingAttempt.NotDue);
        (await bed.ServiceAsync(8)).ShouldBe(ReadingAttempt.Completed);
    }

    [Test]
    public async Task No_reading_while_a_run_is_at_work()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        using var go = new ManualResetEventSlim();
        bed.Bed.Llm.Steps.Enqueue(_ =>
        {
            go.Wait(WaitLimit);
            return ScriptedLlm.Text("late");
        });
        var started = await bed.Bed.StartRunAsync("slow");

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Busy);

        bed.Requests.ShouldBeEmpty();
        go.Set();
        await bed.Bed.SettledAsync(started);
    }

    [Test]
    public async Task The_newest_hundred_and_twenty_are_read_in_three_calls_and_the_rest_only_counted()
    {
        await using var bed = await ReadingBed.StartAsync();
        var store = bed.Bed.Factory.Services.GetRequiredService<OrchestrationRunStore>();
        RestoreNotes(bed, store, 125);

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.Select(request => request.Message.Split('\n').Length).ShouldBe([40, 40, 40]);
        bed.Requests[0].Message.ShouldStartWith("m001 | note 125\n");
        bed.Requests[2].Message.ShouldEndWith("m040 | note 6");
        (await ReadingBed.CountAsync("memory_readings", "messages = 120 AND left_out_by_limit = 5 AND calls = 3")).ShouldBe(1);
    }

    [Test]
    public async Task The_logs_hold_no_content()
    {
        var runner = new CapturingLogger<LongTurnReadingRunner>();
        var model = new CapturingLogger<ReadingModel>();
        var worker = new CapturingLogger<LongTurnReadingWorker>();
        await using var bed = await ReadingBed.StartAsync(services: services =>
        {
            services.AddSingleton<ILogger<LongTurnReadingRunner>>(runner);
            services.AddSingleton<ILogger<ReadingModel>>(model);
            services.AddSingleton<ILogger<LongTurnReadingWorker>>(worker);
        });
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("Geheimwort im Satz.");
        bed.Llm.ReadingStep = (_, _) => throw new InvalidOperationException("Geheimwort " + Sentence);
        await bed.ReadAsync();

        worker.Messages.Count(entry => entry.Message.EndsWith("time zone " + TimeZoneInfo.Utc.Id, StringComparison.Ordinal)).ShouldBe(1);
        var texts = runner.Messages.Concat(model.Messages).Select(entry => entry.Message).ToList();
        texts.ShouldNotBeEmpty();
        texts.ShouldAllBe(text => !text.Contains("Steuer") && !text.Contains("Geheimwort"));
    }

    [Test]
    public async Task The_service_reads_for_a_switched_on_owner_once_and_leaves_a_busy_one_until_the_next_day()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var worker = bed.Bed.Factory.Services.GetRequiredService<LongTurnReadingWorker>();

        bed.Clock.MoveToNight(1);
        await worker.LookAsync(CancellationToken.None);
        await worker.LookAsync(CancellationToken.None);

        bed.Requests.Count.ShouldBe(1);
        (await ReadingBed.CountAsync("memory_readings")).ShouldBe(1);

        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("another");
        using var go = new ManualResetEventSlim();
        bed.Bed.Llm.Steps.Enqueue(_ =>
        {
            go.Wait(WaitLimit);
            return ScriptedLlm.Text("late");
        });
        var started = await bed.Bed.StartRunAsync("slow");
        await worker.LookAsync(CancellationToken.None);
        go.Set();
        await bed.Bed.SettledAsync(started);
        await bed.Bed.IdleAsync();
        await worker.LookAsync(CancellationToken.None);

        bed.Requests.Count.ShouldBe(1);
    }

    /// <summary>Puts answered runs of one note each into the run store, the last one newest; returns their conversations.</summary>
    private static List<Guid> RestoreNotes(ReadingBed bed, OrchestrationRunStore store, int count)
    {
        var now = DateTime.UtcNow;
        var ids = new List<Guid>();
        for (var number = 1; number <= count; number++)
        {
            var id = Guid.NewGuid();
            var record = new RunRecord(
                OrchestrationRunStatus.Answered, OrchestrationStopReason.None, now.AddMilliseconds(number), false, false, false,
                [new RunMessageView(RunMessageRole.Assistant, "done", [])],
                [new MessageSegment(MessageSegmentKind.Speech, "note " + number)], null, [], [], []);
            store.Restore(OrchestrationRunState.Restore(id, bed.OwnerId, id, number, now, false, record, []));
            ids.Add(id);
        }

        return ids;
    }

    private static LLMProviderResponse Broken(string how, string answer) => how switch
    {
        "malformed" => ScriptedLlm.Text(answer[..^1]),
        "cut" => new LLMProviderResponse { Content = answer, OutputTruncated = true },
        "failed" => new LLMProviderResponse { Content = answer, Success = false, Error = "x" },
        _ => throw new HttpRequestException("x"),
    };

    /// <summary>Holds the first call (or the second question) until the test releases it; the provider ignores cancellation.</summary>
    private static (TaskCompletionSource Entered, TaskCompletionSource<LLMProviderResponse> Release) Hang(ReadingBed bed, bool secondOnly = false)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<LLMProviderResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        bed.Llm.ReadingStep = (request, _) =>
        {
            if (secondOnly && request.SystemPrompt == ReadingInstructions.LongTurns)
            {
                return Task.FromResult(ScriptedLlm.Text(ReadingBed.Matters((1, Matter))));
            }

            entered.TrySetResult();
            return release.Task;
        };
        return (entered, release);
    }

    private static async Task SeedAsync(
        ReadingBed bed, string text, MemoryKind kind, MemoryItemOrigin origin, MemoryItemStatus status = MemoryItemStatus.Active,
        bool ownerFact = false)
    {
        await using var context = CogiArt.Ratio.Tests.Integration.TestDatabase.CreateContext();
        var now = DateTime.UtcNow;
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(),
            OwnerId = bed.OwnerId,
            Kind = kind,
            Text = text,
            OriginQuote = text,
            Origin = origin,
            Status = status,
            CreatedUtc = now,
            ChangedUtc = now,
            ReviewUtc = now,
            IsOwnerFact = ownerFact,
        });
        await context.SaveChangesAsync();
    }
}
