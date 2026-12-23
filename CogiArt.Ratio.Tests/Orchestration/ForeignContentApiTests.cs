// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The flag <c>foreignContent</c> of a run's view, which makes the UI mark an answer before it reads it aloud: set once anything that
/// is not the owner's own words entered the conversation (pasted text or a call of a tool), kept for the runs that continue it, not set
/// for a conversation of the owner's words alone.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ForeignContentApiTests
{
    private static readonly string ReadKey = OrchestrationTestBed.Key(FakeAppPeer.ListTool);

    [Test]
    public async Task The_owners_own_words_are_not_foreign()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Hello."));

        var run = await bed.RunAsync("Hi.");

        Foreign(run).ShouldBeFalse();
    }

    [Test]
    public async Task A_read_of_an_app_marks_the_run_and_the_runs_that_continue_it()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(ReadKey, new { filter = "a" }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Found."));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("As I said."));

        var first = await bed.RunAsync("What is there?");
        var next = await bed.RunAsync("Say it again.", first.GetProperty("id").GetGuid());

        Foreign(first).ShouldBeTrue();
        Foreign(next).ShouldBeTrue();
    }

    [Test]
    public async Task Pasted_text_marks_the_run()
    {
        await using var bed = await OrchestrationTestBed.StartAsync();
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Read."));

        var run = await bed.RunSegmentsAsync([OrchestrationTestBed.Speech("Read this"), OrchestrationTestBed.Pasted("A mail")]);

        Foreign(run).ShouldBeTrue();
    }

    private static bool Foreign(JsonElement run) => run.GetProperty("foreignContent").GetBoolean();
}
