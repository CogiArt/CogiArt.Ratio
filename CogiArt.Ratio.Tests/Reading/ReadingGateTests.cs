// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Promises;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>The readings share the code of their gate and nothing else: ending or running one never touches the other.</summary>
[TestFixture]
[NonParallelizable]
public class ReadingGateTests
{
    [Test]
    public async Task Ending_the_round_of_the_promises_leaves_the_weekly_reading_at_work()
    {
        await using var bed = await PromiseBed.StartAsync();
        (await bed.PostAsync(ReadingBed.Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.SayAsync();
        var weekly = bed.Bed.Factory.Services.GetRequiredService<LongTurnReadingRunner>();
        Task<ReadingAttempt>? read = null;
        bed.Llm.ReadingStep = (_, _) =>
        {
            bed.Runner.Cancel(bed.OwnerId);
            return Task.FromResult(ScriptedLlm.Text(ReadingBed.NoMatter));
        };
        bed.Llm.PromiseStep = async (_, _) =>
        {
            read = weekly.RunAsync(bed.OwnerId, CancellationToken.None);
            await read;
            return ScriptedLlm.Text(PromiseBed.Found());
        };

        (await bed.RoundAsync()).ShouldBe(ReadingAttempt.Cancelled);

        (await read.ShouldNotBeNull()).ShouldBe(ReadingAttempt.Completed);
    }

    [Test]
    public async Task Ending_the_weekly_reading_leaves_the_round_of_the_promises_at_work()
    {
        await using var bed = await PromiseBed.StartAsync();
        (await bed.PostAsync(ReadingBed.Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await bed.SayAsync();
        var weekly = bed.Bed.Factory.Services.GetRequiredService<LongTurnReadingRunner>();
        Task<ReadingAttempt>? round = null;
        bed.Llm.PromiseStep = (_, _) =>
        {
            weekly.Cancel(bed.OwnerId);
            return Task.FromResult(ScriptedLlm.Text(PromiseBed.Found()));
        };
        bed.Llm.ReadingStep = async (_, _) =>
        {
            round = bed.RoundAsync();
            await round;
            return ScriptedLlm.Text(ReadingBed.NoMatter);
        };

        (await weekly.RunAsync(bed.OwnerId, CancellationToken.None)).ShouldBe(ReadingAttempt.Cancelled);

        (await round.ShouldNotBeNull()).ShouldBe(ReadingAttempt.Completed);
    }

    [Test]
    public async Task A_changed_switch_lets_nothing_pass_even_when_the_caller_brought_a_token_of_its_own()
    {
        await using var bed = await PromiseBed.StartAsync();
        var gate = new ReadingGate(bed.Bed.Factory.Services.GetRequiredService<ReadingModel>(), NullLogger.Instance);
        var llm = (await ((ILlmProviderFactory)bed.Llm).ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();
        var since = DateTime.UtcNow;

        (await gate.PassAsync(bed.OwnerId, since, llm, () => Task.FromResult<DateTime?>(since), CancellationToken.None)).ShouldNotBeNull();
        await Should.ThrowAsync<OperationCanceledException>(() =>
            gate.PassAsync(bed.OwnerId, since, llm, () => Task.FromResult<DateTime?>(null), CancellationToken.None));
    }
}
