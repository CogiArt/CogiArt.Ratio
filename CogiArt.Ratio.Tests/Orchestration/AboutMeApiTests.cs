// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Guard on the requests that reach a model, with a house that delivers every kind: street, postal code and phone never do, nor the
/// family details while their switch is off; the other details stand in the run's instructions and not in those of the memory pass.
/// </summary>
[TestFixture]
[NonParallelizable]
public class AboutMeApiTests
{
    [Test]
    public async Task The_host_asks_the_house_only_for_the_listed_kinds()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);

        bed.Factory.Services.GetRequiredService<AboutMeWanted>().Kinds.ShouldBe(RatioAboutMe.Requested);
    }

    [Test]
    public async Task No_request_to_a_model_carries_a_detail_that_is_not_for_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader, EveryDetailReader>();
        });
        var run = await bed.RunAsync("Hello");
        await bed.MemorySettledAsync(run.GetProperty("id").GetGuid());

        var prompt = bed.Llm.Requests[0].SystemPrompt;
        prompt.ShouldContain(EveryDetailReader.Marker(AboutMeKind.CallName));
        prompt.ShouldContain(AboutMePrompt.FormalSentence);
        prompt.IndexOf(OrchestrationTexts.HardRules, StringComparison.Ordinal)
            .ShouldBeLessThan(prompt.IndexOf(AboutMePrompt.Begin, StringComparison.Ordinal));
        bed.PassLlm.Requests.ShouldNotBeEmpty();
        bed.PassLlm.AllText.ShouldNotContain(EveryDetailReader.Marker(AboutMeKind.CallName));
        foreach (var kind in EveryDetailReader.NeverToAModel.Concat(EveryDetailReader.Family))
        {
            (bed.Llm.AllText + bed.PassLlm.AllText).ShouldNotContain(EveryDetailReader.Marker(kind));
        }
    }
}
