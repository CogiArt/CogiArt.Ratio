// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>What the owner's clicks, a deletion, the daily tidy and a reset do to the lines.</summary>
[TestFixture]
[NonParallelizable]
public class PromiseDataApiTests
{
    [Test]
    public async Task Done_and_not_needed_can_be_taken_back_until_the_tidy_which_runs_with_the_switch_off()
    {
        await using var bed = await WithLinesAsync("done", "dropped");
        var done = await bed.LineAsync("done");
        var dropped = await bed.LineAsync("dropped");

        (await bed.DecideAsync(done, "Done")).ShouldBe(HttpStatusCode.OK);
        (await bed.DecideAsync(dropped, "NotNeeded")).ShouldBe(HttpStatusCode.OK);
        (await bed.LinesAsync()).Select(line => line.GetProperty("end").GetString()).ShouldBe(["Done", "NotNeeded"], ignoreOrder: true);
        (await bed.DecideAsync(done, "Undo")).ShouldBe(HttpStatusCode.OK);
        (await bed.LinesAsync()).Count(line => line.GetProperty("end").ValueKind == JsonValueKind.Null).ShouldBe(1);
        (await bed.DecideAsync(done, "Done")).ShouldBe(HttpStatusCode.OK);
        await bed.PostAsync(PromiseBed.Base + "/off");
        (await bed.LinesAsync()).Count.ShouldBe(2);

        bed.Clock.MoveTo(2, PromiseBed.Morning);
        await bed.TidyAsync();

        (await ReadingBed.CountAsync("promises", "matter IS NULL AND run_id IS NULL AND quote_start IS NULL AND due_on IS NULL")).ShouldBe(2);
        (await bed.LinesAsync()).ShouldBeEmpty();
        (await bed.DecideAsync(done, "Undo")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_tidy_at_a_start_of_the_app_leaves_a_line_of_today_and_clears_one_of_yesterday()
    {
        await using var bed = await WithLinesAsync("done");
        var id = await bed.LineAsync("done");
        await bed.DecideAsync(id, "Done");

        await bed.Bed.RestartAsync();

        (await bed.DecideAsync(id, "Undo")).ShouldBe(HttpStatusCode.OK);
        await bed.DecideAsync(id, "Done");
        bed.Clock.MoveTo(2, TimeSpan.FromMinutes(1));
        await bed.Bed.RestartAsync();
        (await ReadingBed.CountAsync("promises", "matter IS NULL")).ShouldBe(1);
        (await bed.DecideAsync(id, "Undo")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task More_than_ten_lines_ended_today_all_stay_until_the_next_day()
    {
        var matters = Enumerable.Range(0, PromiseLimits.EndedRowsKept + 2).Select(index => $"line {index}").ToArray();
        await using var bed = await WithLinesAsync(matters);
        var first = await bed.LineAsync(matters[0]);
        foreach (var matter in matters)
        {
            await bed.DecideAsync(await bed.LineAsync(matter), "Done");
        }

        await bed.TidyAsync();

        (await ReadingBed.CountAsync("promises", "matter IS NOT NULL")).ShouldBe(matters.Length);
        (await bed.DecideAsync(first, "Undo")).ShouldBe(HttpStatusCode.OK);
        await bed.DecideAsync(first, "Done");
        bed.Clock.MoveTo(2, PromiseBed.Morning);
        await bed.TidyAsync();
        (await ReadingBed.CountAsync("promises")).ShouldBe(PromiseLimits.EndedRowsKept);
    }

    [Test]
    public async Task No_promise_loses_its_text_at_once_and_cannot_be_taken_back()
    {
        await using var bed = await WithLinesAsync("wrong");
        var id = await bed.LineAsync("wrong");

        (await bed.DecideAsync(id, "NoPromise")).ShouldBe(HttpStatusCode.OK);

        (await ReadingBed.CountAsync("promises", "matter IS NULL AND run_id IS NULL AND quote_start IS NULL")).ShouldBe(1);
        (await bed.DecideAsync(id, "Undo")).ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_tidy_keeps_only_the_newest_ten_ended_lines()
    {
        var matters = Enumerable.Range(1, 11).Select(index => $"matter {index}").ToArray();
        await using var bed = await WithLinesAsync(matters);
        var first = await bed.LineAsync(matters[0]);
        foreach (var matter in matters)
        {
            await bed.DecideAsync(await bed.LineAsync(matter), "Done");
        }

        bed.Clock.MoveTo(2, PromiseBed.Morning);
        await bed.TidyAsync();

        (await ReadingBed.CountAsync("promises")).ShouldBe(10);
        (await ReadingBed.CountAsync("promises", $"id = '{first}'")).ShouldBe(0);
    }

    [Test]
    public async Task A_deleted_conversation_takes_its_lines_but_not_a_kept_or_a_tidied_one()
    {
        await using var bed = await PromiseBed.StartAsync();
        var runId = await bed.SayAsync();
        bed.Script(PromiseBed.Found("open", "kept", "done", "tidied"));
        await bed.RoundAsync();
        await bed.DecideAsync(await bed.LineAsync("tidied"), "Done");
        bed.Clock.MoveTo(2, PromiseBed.Morning);
        await bed.TidyAsync();
        (await bed.DecideAsync(await bed.LineAsync("kept"), "Keep")).ShouldBe(HttpStatusCode.OK);
        await bed.DecideAsync(await bed.LineAsync("done"), "Done");

        (await bed.Bed.Client.DeleteAsync($"/api/conversations/{runId}")).IsSuccessStatusCode.ShouldBeTrue();

        (await ReadingBed.CountAsync("promises")).ShouldBe(2);
        (await ReadingBed.CountAsync("promise_messages")).ShouldBe(0);
        var line = (await bed.LinesAsync()).ShouldHaveSingleItem();
        line.GetProperty("matter").GetString().ShouldBe("kept");
        line.GetProperty("kept").GetBoolean().ShouldBeTrue();
        line.GetProperty("quote").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_matter_that_already_stands_open_gets_no_second_line()
    {
        await using var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        await bed.SayAsync(PromiseBed.Sentence);
        bed.Script(PromiseBed.Found("Send the file"));

        await bed.RoundAsync();

        bed.FindRequests.Count.ShouldBe(2);
        (await bed.LinesAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_reset_and_a_new_setup_leave_the_switch_off_and_no_line()
    {
        await using var bed = await WithLinesAsync("open");

        await using (var scope = bed.Bed.Factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOwnerReset>().ResetAsync(DateTime.UtcNow);
        }

        (await bed.Bed.Client.PostAsJsonAsync("/api/session/setup", new { password = "another-owner-password-9f1c" }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bed.StateAsync()).GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await bed.LinesAsync()).ShouldBeEmpty();
        await bed.TidyAsync();
        (await ReadingBed.CountAsync("promises")).ShouldBe(0);
        (await ReadingBed.CountAsync("promise_messages")).ShouldBe(0);
        (await ReadingBed.CountAsync("promise_switches")).ShouldBe(0);
    }

    private static async Task<PromiseBed> WithLinesAsync(params string[] matters)
    {
        var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Script(PromiseBed.Found(matters));
        await bed.RoundAsync();
        return bed;
    }
}
