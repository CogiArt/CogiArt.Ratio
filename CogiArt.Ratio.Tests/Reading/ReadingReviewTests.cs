// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>
/// The corrections of the review: the seven days after every sending, nothing more sent once the switch or the model changed, hostile
/// answers, hidden conversations, the lock order and the owner's consent ending with the owner row.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReadingReviewTests
{
    private const string Sentence = "Die Steuererklärung muss ich noch machen.";
    private const string Matter = "Steuererklärung";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    [Test]
    public async Task An_attempt_that_sent_nothing_is_tried_again_the_next_day()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Llm.HasModel = false;
        (await bed.ServiceAsync(1)).ShouldBe(ReadingAttempt.NoModel);
        bed.Llm.HasModel = true;

        (await bed.ServiceAsync(1)).ShouldBe(ReadingAttempt.NotDue);
        (await bed.ServiceAsync(2)).ShouldBe(ReadingAttempt.Completed);
    }

    [TestCase("switched off")]
    [TestCase("switched off and on")]
    [TestCase("another model")]
    [TestCase("another provider")]
    public async Task Nothing_more_is_sent_once_the_switch_or_the_model_changed(string change)
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Llm.ReadingStep = async (request, _) =>
        {
            switch (change)
            {
                case "switched off":
                    await ReadingBed.ExecuteAsync("UPDATE memory_long_turn_switches SET long_turns_since_utc = NULL");
                    break;
                case "switched off and on":
                    await ReadingBed.ExecuteAsync("UPDATE memory_long_turn_switches SET long_turns_since_utc = now()");
                    break;
                case "another model":
                    bed.Llm.ResolvedModelId = "other-model";
                    break;
                default:
                    bed.Llm.ResolvedName = "Other provider";
                    break;
            }

            return ScriptedLlm.Text(ReadingBed.Matters((1, Matter)));
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Cancelled);

        bed.Requests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync("memory_readings", "outcome = 'Cancelled' AND calls = 1")).ShouldBe(1);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task A_reading_ends_even_when_saving_off_fails()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<LLMProviderResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        bed.Llm.ReadingStep = (_, _) =>
        {
            entered.TrySetResult();
            return release.Task;
        };
        var reading = bed.ReadAsync();
        await entered.Task.WaitAsync(WaitLimit);
        await ReadingBed.ExecuteAsync(
            "CREATE FUNCTION integration_test_refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$; "
            + "CREATE TRIGGER integration_test_refuse BEFORE UPDATE ON memory_long_turn_switches FOR EACH STATEMENT EXECUTE FUNCTION integration_test_refuse()");
        try
        {
            try
            {
                (await bed.PostAsync(ReadingBed.Base + "/off")).IsSuccessStatusCode.ShouldBeFalse();
            }
            catch (Exception exception) when (exception is not ShouldAssertException)
            {
                TestContext.Out.WriteLine(exception.GetType().Name);
            }

            (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Cancelled);
        }
        finally
        {
            release.TrySetResult(ScriptedLlm.Text(ReadingBed.NoMatter));
            await ReadingBed.ExecuteAsync("DROP FUNCTION integration_test_refuse() CASCADE");
        }
    }

    [Test]
    public async Task A_matter_that_is_the_message_or_longer_than_six_words_is_thrown_away()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters(
            (1, "  die STEUERERKLÄRUNG muss ich noch machen. "), (1, "one two three four five six seven"), (1, "one two three four five six")));

        await bed.ReadAsync();

        (await ReadingBed.ScalarAsync<string>("SELECT matter AS \"Value\" FROM memory_guesses")).ShouldBe("one two three four five six");
        (await ReadingBed.CountAsync("memory_readings", "named = 3 AND discarded_invalid = 2")).ShouldBe(1);
    }

    [TestCase("\\ud800")]
    [TestCase("\\u0000")]
    [TestCase("\\u0001")]
    [TestCase("raw")]
    public async Task A_hostile_string_costs_only_its_entry(string hostile)
    {
        hostile = Raw(hostile);
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script("{\"matters\":[{\"message\":\"m001\",\"matter\":\"bad" + hostile + "\",\"turn\":\"Year\"},"
            + "{\"message\":\"m001" + hostile + "\",\"matter\":\"x\",\"turn\":\"Year\"},"
            + "{\"message\":\"m001\",\"matter\":\"x\",\"turn\":\"Year\",\"k" + hostile + "\":1},"
            + "{\"message\":\"m001\",\"matter\":\"good\",\"turn\":\"Year\"}]}");

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(1);
        (await ReadingBed.CountAsync("memory_guesses", "matter = 'good'")).ShouldBe(1);
    }

    [TestCase("\\ud800")]
    [TestCase("\\u0000")]
    [TestCase("raw")]
    public async Task A_hostile_string_in_the_second_answer_costs_only_its_candidate(string hostile)
    {
        hostile = Raw(hostile);
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        var second = 0;
        bed.Llm.ReadingStep = (request, _) => Task.FromResult(ScriptedLlm.Text(
            request.SystemPrompt == ReadingInstructions.LongTurns
                ? ReadingBed.Matters((1, "first"), (1, "second"))
                : second++ == 0 ? ReadingBed.Clear.Replace("\"sentence\":\"none\"", "\"sentence\":\"" + hostile + "\"") : ReadingBed.Clear));

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("memory_readings", "blocked_unclear = 1 AND stored = 1")).ShouldBe(1);
    }

    /// <summary>Half a surrogate pair cannot stand in an attribute argument, so the case names it.</summary>
    private static string Raw(string hostile) => hostile == "raw" ? ((char)0xD800).ToString() : hostile;

    [Test]
    public async Task A_guess_of_a_hidden_conversation_is_neither_sent_nor_counted()
    {
        await using var bed = await ReadingBed.StartAsync();
        var conversation = await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, "first"), (1, "second"), (1, "third")));
        await bed.ReadAsync();
        bed.Bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Remove(bed.OwnerId, conversation);

        var counts = (await bed.GetAsync(ReadingBed.Base)).GetProperty("counts");
        counts.GetProperty("waiting").GetInt32().ShouldBe(0);
        counts.GetProperty("shown").GetInt32().ShouldBe(0);
        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("Und wieder.");
        bed.Requests.Clear();
        bed.Script(ReadingBed.Matters((1, "first")));
        await bed.ReadAsync();

        bed.SecondRequests.ShouldHaveSingleItem().Message.ShouldEndWith("Stored entries:\n");
    }

    [Test]
    public async Task A_conversation_deleted_while_the_second_question_is_prepared_takes_its_guess_out_of_it()
    {
        await using var bed = await ReadingBed.StartAsync();
        var conversation = await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, "Vignette")));
        await bed.ReadAsync();
        await ReadingBed.AgeReadingsAsync();
        await bed.SayAsync("Und die Steuer.");
        var runs = bed.Bed.Factory.Services.GetRequiredService<OrchestrationRunStore>();
        bed.Requests.Clear();
        bed.Script(ReadingBed.Matters((1, Matter)));
        bed.Llm.OnResolve = () =>
        {
            if (bed.Requests.Count == 1)
            {
                runs.Remove(bed.OwnerId, conversation);
            }
        };

        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.SecondRequests.ShouldHaveSingleItem().Message.ShouldNotContain("Vignette");
    }

    [Test]
    public async Task Tidying_an_earlier_owner_locks_the_runs_of_the_evidence_first()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        await ReadingBed.ExecuteAsync("UPDATE owner_account SET created_utc = created_utc + interval '1 second'");
        Task tidying;

        await using (var context = TestDatabase.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlRawAsync("SELECT id FROM conversation_runs FOR UPDATE");
            tidying = bed.Runner.TidyAsync(bed.OwnerId, CancellationToken.None);
            await Task.WhenAny(tidying, Task.Delay(TimeSpan.FromSeconds(2)));
            tidying.IsCompleted.ShouldBeFalse();
            await transaction.RollbackAsync();
        }

        await tidying.WaitAsync(WaitLimit);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task The_readings_of_an_earlier_owner_neither_show_nor_count_for_the_seven_days()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        await ReadingBed.ExecuteAsync("UPDATE owner_account SET created_utc = now()");

        (await bed.GetAsync(ReadingBed.Base)).GetProperty("lastReading").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        (await bed.PostAsync(ReadingBed.Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.SayAsync("Und die Vignette.");

        (await bed.ServiceAsync(1)).ShouldBe(ReadingAttempt.Completed);
    }

    [TestCase("no")]
    [TestCase("yes")]
    [TestCase("delete all")]
    public async Task An_answer_locks_the_run_of_the_evidence_first(string answer)
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        var guess = $"{ReadingBed.Base}/guesses/{(await bed.GuessesAsync())[0].GetProperty("id").GetGuid()}";
        Task<HttpResponseMessage> call;

        await using (var context = TestDatabase.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlRawAsync("SELECT id FROM conversation_runs FOR UPDATE");
            call = answer switch
            {
                "no" => bed.PostAsync(guess + "/no"),
                "yes" => bed.PostAsync(guess + "/yes", new { }),
                _ => bed.Bed.Client.DeleteAsync(ReadingBed.Base + "/guesses"),
            };
            await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(2)));
            call.IsCompleted.ShouldBeFalse();
            await transaction.RollbackAsync();
        }

        (await call.WaitAsync(WaitLimit)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Storing_locks_the_runs_in_the_order_of_their_ids()
    {
        await using var bed = await ReadingBed.StartAsync();
        var older = await bed.SayAsync("note 0");
        var newer = await bed.SayAsync("note 1");
        for (var number = 2; string.CompareOrdinal(newer.ToString(), older.ToString()) < 0; number++)
        {
            (older, newer) = (newer, await bed.SayAsync("note " + number));
        }

        var messages = (await ReadingBed.CountAsync("conversation_runs"));
        bed.Script(ReadingBed.Matters((1, "newest"), (2, "older")));
        Task<ReadingAttempt> reading;

        await using (var context = TestDatabase.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.Database.ExecuteSqlAsync($"SELECT id FROM conversation_runs WHERE id = {older} FOR UPDATE");
            reading = bed.ReadAsync();
            await Task.WhenAny(reading, Task.Delay(TimeSpan.FromSeconds(3)));
            reading.IsCompleted.ShouldBeFalse();
            await ReadingBed.ExecuteAsync($"SELECT id FROM conversation_runs WHERE id = '{newer}' FOR UPDATE NOWAIT");
            await transaction.RollbackAsync();
        }

        (await reading.WaitAsync(WaitLimit)).ShouldBe(ReadingAttempt.Completed);
        messages.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Test]
    public async Task A_reset_and_a_new_setup_leave_the_switch_off_and_no_guess()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter), (1, "Vignette")));
        await bed.ReadAsync();
        await bed.PostAsync($"{ReadingBed.Base}/guesses/{(await bed.GuessesAsync())[0].GetProperty("id").GetGuid()}/no");

        await using (var scope = bed.Bed.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOwnerReset>().ResetAsync(DateTime.UtcNow);
        }

        (await bed.ServiceAsync(8)).ShouldBe(ReadingAttempt.SwitchedOff);
        bed.Clock.MoveToNight(0);
        (await bed.Bed.Client.PostAsJsonAsync("/api/session/setup", new { password = "another-owner-password-9f1c" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var state = await bed.GetAsync(ReadingBed.Base);
        state.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        state.GetProperty("counts").GetProperty("declined").GetInt32().ShouldBe(0);
        state.GetProperty("counts").GetProperty("waiting").GetInt32().ShouldBe(0);
        (await bed.GuessesAsync()).ShouldBeEmpty();
        (await bed.PostAsync(ReadingBed.Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
    }

    [Test]
    public async Task Tidying_removes_the_guesses_of_an_earlier_owner()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);
        bed.Script(ReadingBed.Matters((1, Matter)));
        await bed.ReadAsync();
        await ReadingBed.ExecuteAsync("UPDATE owner_account SET created_utc = created_utc + interval '1 second'");

        await bed.Runner.TidyAsync(bed.OwnerId, CancellationToken.None);

        (await ReadingBed.CountAsync("memory_guesses")).ShouldBe(0);
        (await bed.GetAsync(ReadingBed.Base)).GetProperty("enabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task Password_change_sign_in_house_mark_and_restart_leave_the_switch_on()
    {
        await using var bed = await ReadingBed.StartAsync();
        await bed.SayAsync(Sentence);

        await bed.Bed.RestartAsync();
        await using (var scope = bed.Bed.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>().MarkSignInAtHouseAsync(DateTime.UtcNow);
        }

        await ReadingBed.ExecuteAsync("UPDATE owner_account SET credential_version = credential_version + 1, password_changed_utc = now()");

        (await ReadingBed.CountAsync("memory_long_turn_switches", "long_turns_since_utc IS NOT NULL")).ShouldBe(1);
        (await bed.ReadAsync()).ShouldBe(ReadingAttempt.Completed);
    }
}
