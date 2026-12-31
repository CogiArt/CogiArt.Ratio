// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Memory;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The round end to end with a scripted model: what is sent, what is kept, when it stops and what it never reads.</summary>
[TestFixture]
[NonParallelizable]
public class PromiseRoundApiTests
{
    [Test]
    public async Task It_is_off_by_default_and_calls_nothing_then()
    {
        await using var bed = await PromiseBed.StartAsync(on: false);
        await bed.SayAsync();

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.SwitchedOff);

        bed.Requests.ShouldBeEmpty();
        var state = await bed.StateAsync();
        state.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        state.GetProperty("measuredModel").GetString().ShouldBe(PromiseLimits.MeasuredModel);
        state.GetProperty("receiver").GetProperty("model").GetString().ShouldBe(ScriptedLlm.ModelId);
        state.GetProperty("timeZone").GetString().ShouldBe(TimeZoneInfo.Utc.Id);
    }

    [Test]
    public async Task A_message_after_the_beginning_is_sent_once_and_its_line_is_kept_after_three_free_answers()
    {
        await using var bed = await PromiseBed.StartAsync(on: false);
        await bed.SayAsync("before the switch");
        await bed.PostAsync(PromiseBed.Base + "/on");
        var runId = await bed.SayAsync();
        bed.Script(PromiseBed.Found("Send the file"));

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        var sent = bed.Clock.GetUtcNow().UtcDateTime;
        var find = bed.FindRequests.ShouldHaveSingleItem();
        find.Message.ShouldBe(string.Create(
            CultureInfo.InvariantCulture, $"Today is {sent:dddd}, {sent:yyyy-MM-dd}.\n\nMessage:\n{PromiseBed.Sentence}"));
        find.ConversationHistory.ShouldBeEmpty();
        find.AvailableFunctions.ShouldBeEmpty();
        bed.GuardRequests.Count.ShouldBe(PromiseLimits.GuardAsks);
        var line = (await bed.LinesAsync()).ShouldHaveSingleItem();
        line.GetProperty("matter").GetString().ShouldBe("Send the file");
        line.GetProperty("quote").GetString().ShouldBe(PromiseBed.Quote);
        line.GetProperty("runId").GetGuid().ShouldBe(runId);
        line.GetProperty("kept").GetBoolean().ShouldBeFalse();
        var state = await bed.StateAsync();
        state.GetProperty("lastRoundUtc").ValueKind.ShouldBe(JsonValueKind.String);
        state.GetProperty("notKept").GetInt32().ShouldBe(0);

        await bed.SayAsync("I will call Bo.");
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.NotDue);
    }

    [TestCase("""{"subjects":["health"]}""")]
    [TestCase("unreadable")]
    [TestCase(null)]
    public async Task An_answer_that_is_not_free_ends_the_asking_and_the_line_is_only_counted(string? guard)
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Llm.PromiseStep = (request, _) => request.SystemPrompt == PromiseInstructions.Find
            ? Task.FromResult(ScriptedLlm.Text(PromiseBed.Found("Send the file")))
            : guard is null ? throw new OperationCanceledException() : Task.FromResult(ScriptedLlm.Text(guard));

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.GuardRequests.ShouldHaveSingleItem();
        (await bed.LinesAsync()).ShouldBeEmpty();
        (await bed.StateAsync()).GetProperty("notKept").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task A_model_that_is_down_for_the_whole_round_counts_every_tried_message_and_the_next_round_starts_at_nothing()
    {
        await using var bed = await PromiseBed.StartAsync();
        await SayNumberedAsync(bed, 5);
        bed.Llm.PromiseStep = (_, _) => throw new OperationCanceledException();

        await bed.RoundAsync();

        (await UnansweredAsync(bed)).ShouldBe(PromiseLimits.SilentCallsToEndRound);
        bed.Script(PromiseBed.Found());
        bed.Clock.MoveTo(2, PromiseBed.Morning);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);
        (await UnansweredAsync(bed)).ShouldBe(0);
    }

    [Test]
    public async Task An_unreadable_answer_of_the_finder_counts_the_message()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Script("unreadable");

        await bed.RoundAsync();

        (await UnansweredAsync(bed)).ShouldBe(1);
    }

    [TestCase("")]
    [TestCase(null)]
    public async Task A_guard_without_content_counts_the_message_once_keeps_no_line_and_marks_it_read(string? guard)
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Llm.PromiseStep = (request, _) => request.SystemPrompt == PromiseInstructions.Find
            ? Task.FromResult(ScriptedLlm.Text(PromiseBed.Found("Send the file", "Call Anna")))
            : guard is null ? throw new OperationCanceledException() : Task.FromResult(ScriptedLlm.Text(guard));

        await bed.RoundAsync();

        (await UnansweredAsync(bed)).ShouldBe(1);
        (await bed.LinesAsync()).ShouldBeEmpty();
        (await ReadingBed.CountAsync("promise_messages", "read")).ShouldBe(1);
    }

    [TestCase("""{"subjects":["health"]}""")]
    [TestCase("unreadable")]
    public async Task A_guard_answer_that_is_there_and_not_free_is_no_missing_answer(string guard)
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Script(PromiseBed.Found("Send the file"), guard);

        await bed.RoundAsync();

        (await UnansweredAsync(bed)).ShouldBe(0);
    }

    [Test]
    public async Task A_conversation_deleted_during_the_finder_call_is_not_counted()
    {
        await using var bed = await PromiseBed.StartAsync();
        var runId = await bed.SayAsync();
        bed.Llm.PromiseStep = async (_, _) =>
        {
            (await bed.Bed.Client.DeleteAsync($"/api/conversations/{runId}")).IsSuccessStatusCode.ShouldBeTrue();
            return ScriptedLlm.Text("unreadable");
        };

        await bed.RoundAsync();

        (await UnansweredAsync(bed)).ShouldBe(0);
    }

    [TestCase("switched off")]
    [TestCase("switched off and on")]
    [TestCase("another model")]
    [TestCase("another provider")]
    public async Task Nothing_more_is_sent_once_the_switch_or_the_model_changed(string change)
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Llm.PromiseStep = async (_, _) =>
        {
            switch (change)
            {
                case "switched off":
                    await ReadingBed.ExecuteAsync("UPDATE promise_switches SET since_utc = NULL");
                    break;
                case "switched off and on":
                    await ReadingBed.ExecuteAsync("UPDATE promise_switches SET since_utc = now()");
                    break;
                case "another model":
                    bed.Llm.ResolvedModelId = "other-model";
                    break;
                default:
                    bed.Llm.ResolvedName = "Other provider";
                    break;
            }

            return ScriptedLlm.Text(PromiseBed.Found("Send the file"));
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Cancelled);

        bed.Requests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
    }

    [Test]
    public async Task A_failed_finder_call_is_tried_once_more_on_a_later_day_and_then_never()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Script("unreadable");
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.NothingToRead);

        bed.Clock.MoveTo(2, PromiseBed.Morning);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);
        bed.Clock.MoveTo(3, PromiseBed.Morning);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.NothingToRead);

        bed.Requests.Count.ShouldBe(PromiseLimits.MaxTries);
        bed.Requests[1].Message.ShouldBe(bed.Requests[0].Message);
    }

    [Test]
    public async Task A_round_reads_the_oldest_forty_and_the_rest_on_the_next_day()
    {
        await using var bed = await PromiseBed.StartAsync();
        for (var index = 0; index <= PromiseLimits.MessagesPerRound; index++)
        {
            await bed.SayAsync($"message {index}");
        }

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.Count.ShouldBe(PromiseLimits.MessagesPerRound);
        bed.Requests[0].Message.ShouldEndWith("\nmessage 0");
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(1);
        bed.Clock.MoveTo(2, PromiseBed.Morning);
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(0);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);
        bed.Requests[^1].Message.ShouldEndWith($"\nmessage {PromiseLimits.MessagesPerRound}");
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task At_twelve_the_begun_message_is_finished_and_no_new_one_is_sent()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        await bed.SayAsync("second");
        bed.Clock.MoveTo(1, new TimeSpan(11, 59, 0));
        bed.Llm.PromiseStep = (request, _) =>
        {
            bed.Clock.MoveTo(1, new TimeSpan(12, 0, 30));
            return Task.FromResult(ScriptedLlm.Text(
                request.SystemPrompt == PromiseInstructions.Find ? PromiseBed.Found("Send the file") : PromiseBed.Free));
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.FindRequests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync("promises")).ShouldBe(1);
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task While_a_run_is_at_work_nothing_is_sent_and_a_later_look_of_the_same_morning_works()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        using var go = new ManualResetEventSlim();
        bed.Bed.Llm.Steps.Enqueue(_ =>
        {
            go.Wait(TimeSpan.FromSeconds(20));
            return ScriptedLlm.Text("late");
        });
        await bed.Bed.StartRunAsync("slow");

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Busy);
        bed.Requests.ShouldBeEmpty();
        go.Set();
        await bed.Bed.IdleAsync();

        await bed.Bed.Factory.Services.GetRequiredService<PromiseWorker>().LookAsync(CancellationToken.None);

        bed.FindRequests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_round_cut_off_by_a_stop_is_taken_up_on_the_next_day_after_the_restart()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        await bed.SayAsync("second");
        using var stopping = new CancellationTokenSource();
        bed.Llm.PromiseStep = (_, _) =>
        {
            stopping.Cancel();
            return Task.FromResult(ScriptedLlm.Text(PromiseBed.Found("Send the file")));
        };
        (await bed.Runner.RunAsync(bed.OwnerId, stopping.Token)).ShouldBe(ReadingAttempt.Cancelled);
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(1);
        await bed.Bed.RestartAsync();
        bed.Script(PromiseBed.Found("Send the file"));
        bed.Clock.MoveTo(2, PromiseBed.Morning);

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("promises")).ShouldBe(1);
    }

    [TestCase("switched off", ReadingAttempt.Cancelled)]
    [TestCase("another model", ReadingAttempt.Cancelled)]
    [TestCase("deleted", ReadingAttempt.Completed)]
    public async Task After_a_change_during_the_first_question_of_the_guard_no_second_one_is_sent(string change, ReadingAttempt outcome)
    {
        await using var bed = await PromiseBed.StartAsync();
        var runId = await bed.SayAsync();
        var changed = false;
        bed.Llm.PromiseStep = async (request, _) =>
        {
            if (request.SystemPrompt == PromiseInstructions.Find)
            {
                return ScriptedLlm.Text(PromiseBed.Found("Send the file"));
            }

            switch (change)
            {
                case "switched off":
                    await ReadingBed.ExecuteAsync("UPDATE promise_switches SET since_utc = NULL");
                    break;
                case "another model":
                    bed.Llm.ResolvedModelId = "other-model";
                    break;
                default:
                    changed = (await bed.Bed.Client.DeleteAsync($"/api/conversations/{runId}")).IsSuccessStatusCode;
                    return ScriptedLlm.Text(PromiseBed.Free);
            }

            changed = true;
            return ScriptedLlm.Text(PromiseBed.Free);
        };

        (await bed.RoundAsync()).ShouldBe(outcome);

        changed.ShouldBeTrue();

        bed.GuardRequests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
    }

    [Test]
    public async Task Nothing_is_stored_for_a_conversation_deleted_before_the_saving()
    {
        await using var bed = await PromiseBed.StartAsync();
        var runId = await bed.SayAsync();
        var asked = 0;
        bed.Llm.PromiseStep = async (request, _) =>
        {
            if (request.SystemPrompt == PromiseInstructions.Find)
            {
                return ScriptedLlm.Text(PromiseBed.Found("Send the file"));
            }

            if (++asked == PromiseLimits.GuardAsks)
            {
                (await bed.Bed.Client.DeleteAsync($"/api/conversations/{runId}")).IsSuccessStatusCode.ShouldBeTrue();
            }

            return ScriptedLlm.Text(PromiseBed.Free);
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
    }

    [Test]
    public async Task Heard_text_is_never_read_alone_or_beside_typed_words()
    {
        await using var bed = await PromiseBed.StartAsync();
        var heard = new { kind = "Heard", text = PromiseBed.Sentence };
        Guid[] said =
        [
            await bed.SayAsync([heard]),
            await bed.SayAsync([OrchestrationTestBed.Speech("typed beside it"), heard]),
        ];
        var runs = bed.Bed.Factory.Services.GetRequiredService<OrchestrationRunStore>()
            .AllConversations(bed.OwnerId).SelectMany(conversation => conversation).ToList();
        foreach (var id in said)
        {
            var run = runs.Single(entry => entry.Id == id);
            run.Status.ShouldBe(OrchestrationRunStatus.Answered);
            run.Answers().Count.ShouldBeGreaterThan(0);
        }

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.NothingToRead);
        bed.Requests.ShouldBeEmpty();

        await bed.SayAsync(PromiseBed.Sentence);
        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);
        bed.FindRequests.ShouldHaveSingleItem();
    }

    [Test]
    public async Task Three_calls_in_a_row_without_an_answer_end_the_round_and_the_rest_counts_as_left()
    {
        await using var bed = await PromiseBed.StartAsync();
        await SayNumberedAsync(bed, 5);
        bed.Llm.PromiseStep = (_, _) => throw new OperationCanceledException();

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.Count.ShouldBe(PromiseLimits.SilentCallsToEndRound);
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(2);
        await bed.PostAsync(PromiseBed.Base + "/off");
        (await bed.StateAsync()).GetProperty("leftForNextDay").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task Failing_messages_that_are_not_three_in_a_row_hold_up_no_other()
    {
        await using var bed = await PromiseBed.StartAsync();
        await SayNumberedAsync(bed, 6);
        var calls = 0;
        bed.Llm.PromiseStep = (_, _) => ++calls % PromiseLimits.SilentCallsToEndRound == 0
            ? Task.FromResult(ScriptedLlm.Text("unreadable"))
            : throw new OperationCanceledException();

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        bed.Requests.Count.ShouldBe(6);
    }

    [Test]
    public async Task A_second_round_is_refused_while_one_is_at_work()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        ReadingAttempt? second = null;
        bed.Llm.PromiseStep = async (_, _) =>
        {
            second = await bed.RoundAsync();
            return ScriptedLlm.Text(PromiseBed.Found());
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Completed);

        second.ShouldBe(ReadingAttempt.Busy);
        bed.Requests.ShouldHaveSingleItem();
    }

    [Test]
    public async Task Switching_off_over_the_route_during_a_call_stores_nothing_and_sends_nothing_more()
    {
        await using var bed = await PromiseBed.StartAsync();
        await SayNumberedAsync(bed, 2);
        bed.Llm.PromiseStep = async (_, _) =>
        {
            (await bed.PostAsync(PromiseBed.Base + "/off")).IsSuccessStatusCode.ShouldBeTrue();
            return ScriptedLlm.Text(PromiseBed.Found("Send the file"));
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Cancelled);

        bed.Requests.ShouldHaveSingleItem();
        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
    }

    [Test]
    public async Task The_same_matter_due_on_another_day_is_a_line_of_its_own()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        var lines = new[] { null, "2099-01-02", "2099-01-02" }
            .Select(due => new { quote = PromiseBed.Quote, what = "call Anna", due });
        bed.Script(JsonSerializer.Serialize(new { promises = lines }));

        await bed.RoundAsync();

        (await bed.LinesAsync()).Count.ShouldBe(2);
    }

    [TestCase(12)]
    [TestCase(PromiseLimits.LinesPerMessage)]
    public async Task Only_the_first_lines_of_one_message_are_asked_about_and_the_rest_counts_as_not_kept(int named)
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        var matters = Enumerable.Range(1, named).Select(number => $"Matter {number:00}").ToArray();
        bed.Script(PromiseBed.Found(matters));

        await bed.RoundAsync();

        var asked = matters.Take(PromiseLimits.LinesPerMessage).ToArray();
        bed.GuardRequests.Select(request => request.Message).ShouldBe(asked.SelectMany(matter =>
            Enumerable.Repeat(PromiseGuardCall.Question(matter, PromiseBed.Quote), PromiseLimits.GuardAsks)));
        (await bed.LinesAsync()).Select(line => line.GetProperty("matter").GetString()).ShouldBe(asked, ignoreOrder: true);
        (await bed.StateAsync()).GetProperty("notKept").GetInt32().ShouldBe(named - asked.Length);
    }

    private static async Task<int> UnansweredAsync(PromiseBed bed) =>
        (await bed.StateAsync()).GetProperty("unanswered").GetInt32();

    private static async Task SayNumberedAsync(PromiseBed bed, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await bed.SayAsync($"message {index}");
        }
    }

    [Test]
    public async Task The_logs_hold_no_content()
    {
        var runner = new CapturingLogger<PromiseRunner>();
        var model = new CapturingLogger<ReadingModel>();
        await using var bed = await PromiseBed.StartAsync(services: services =>
        {
            services.AddSingleton<ILogger<PromiseRunner>>(runner);
            services.AddSingleton<ILogger<ReadingModel>>(model);
        });
        await bed.SayAsync();
        bed.Llm.PromiseStep = (request, _) => request.SystemPrompt == PromiseInstructions.Find
            ? Task.FromResult(ScriptedLlm.Text(PromiseBed.Found("Send the file")))
            : throw new InvalidOperationException(PromiseBed.Sentence);

        await bed.RoundAsync();

        var messages = runner.Messages.Concat(model.Messages).Select(entry => entry.Message).ToList();
        messages.ShouldContain(message => message.StartsWith("Model call over stored messages failed", StringComparison.Ordinal));
        messages.ShouldNotContain(message => message.Contains("file", StringComparison.OrdinalIgnoreCase));
    }
}
