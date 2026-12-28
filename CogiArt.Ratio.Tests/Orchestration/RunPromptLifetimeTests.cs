// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>Guard: the system prompt, which holds the owner's details, is not kept in memory once a run has ended.</summary>
[TestFixture]
[NonParallelizable]
public class RunPromptLifetimeTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task An_ended_run_holds_no_system_prompt(bool answered)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<IAboutMeReader>();
            collection.AddScoped<IAboutMeReader, EveryDetailReader>();
        });
        bed.Llm.Steps.Enqueue(_ => answered ? ScriptedLlm.Text("Done.") : ScriptedLlm.Text(string.Empty));

        var view = await bed.RunAsync("Hello");

        bed.Llm.Requests[0].SystemPrompt.ShouldContain(EveryDetailReader.Marker(AboutMeKind.CallName));
        using var scope = bed.Factory.Services.CreateScope();
        var ownerId = scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        var id = view.GetProperty("id").GetGuid();
        var state = bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Find(id, ownerId).ShouldNotBeNull();
        state.Status.ToString().ShouldBe(answered ? "Answered" : "Stopped");
        state.SystemPrompt.ShouldBeEmpty();
    }
}
