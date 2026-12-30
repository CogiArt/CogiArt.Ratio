// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The counter of lines that were no promise: the advice from three of the last ten, the stop from five.</summary>
[TestFixture]
[NonParallelizable]
public class PromiseCounterApiTests
{
    private static readonly string[] Matters = ["m1", "m2", "m3", "m4", "m5", "m6"];

    [Test]
    public async Task It_advises_from_three_stops_at_five_and_starts_anew_only_after_the_stop()
    {
        await using var bed = await WithLinesAsync();
        await WrongAsync(bed, 0, 2);
        (await bed.StateAsync()).GetProperty("hint").ValueKind.ShouldBe(JsonValueKind.Null);

        await WrongAsync(bed, 2, 1);
        await bed.PostAsync(PromiseBed.Base + "/off");
        await bed.PostAsync(PromiseBed.Base + "/on");
        var hint = (await bed.StateAsync()).GetProperty("hint");
        hint.GetProperty("total").GetInt32().ShouldBe(3);
        hint.GetProperty("wrong").GetInt32().ShouldBe(3);

        await WrongAsync(bed, 3, 1);
        var four = await bed.StateAsync();
        four.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        four.GetProperty("halted").GetBoolean().ShouldBeFalse();

        await WrongAsync(bed, 4, 1);
        var five = await bed.StateAsync();
        five.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        five.GetProperty("halted").GetBoolean().ShouldBeTrue();

        await bed.PostAsync(PromiseBed.Base + "/on");
        await WrongAsync(bed, 5, 1);
        var anew = await bed.StateAsync();
        anew.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        anew.GetProperty("halted").GetBoolean().ShouldBeFalse();
        anew.GetProperty("hint").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task The_stop_cancels_a_round_at_work()
    {
        await using var bed = await WithLinesAsync();
        await WrongAsync(bed, 0, 4);
        var fifth = await bed.LineAsync(Matters[4]);
        bed.Clock.MoveTo(2, PromiseBed.Morning);
        await bed.SayAsync();
        bed.Llm.PromiseStep = async (_, _) =>
        {
            (await bed.DecideAsync(fifth, "NoPromise")).ShouldBe(HttpStatusCode.OK);
            return ScriptedLlm.Text(PromiseBed.Found("another"));
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Cancelled);

        bed.GuardRequests.Count.ShouldBe(Matters.Length * 3);
    }

    [Test]
    public async Task Only_a_click_that_says_no_promise_can_stop_the_reading()
    {
        string[] eleven = ["w0", "d1", "d2", "d3", "d4", "d5", "d6", "w1", "w2", "w3", "w4"];
        await using var bed = await WithLinesAsync(eleven);
        var done = await bed.LineAsync("d1");
        foreach (var matter in eleven)
        {
            (await bed.DecideAsync(await bed.LineAsync(matter), matter[0] == 'w' ? "NoPromise" : "Done")).ShouldBe(HttpStatusCode.OK);
        }

        (await bed.DecideAsync(done, "Undo")).ShouldBe(HttpStatusCode.OK);

        var state = await bed.StateAsync();
        state.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        state.GetProperty("hint").GetProperty("wrong").GetInt32().ShouldBe(PromiseLimits.HaltFromWrong);
    }

    private static async Task<PromiseBed> WithLinesAsync(string[]? matters = null)
    {
        var bed = await PromiseBed.StartAsync();
        await bed.SayAsync();
        bed.Script(PromiseBed.Found(matters ?? Matters));
        await bed.RoundAsync();
        return bed;
    }

    private static async Task WrongAsync(PromiseBed bed, int from, int count)
    {
        foreach (var matter in Matters.Skip(from).Take(count))
        {
            (await bed.DecideAsync(await bed.LineAsync(matter), "NoPromise")).ShouldBe(HttpStatusCode.OK);
        }
    }
}
