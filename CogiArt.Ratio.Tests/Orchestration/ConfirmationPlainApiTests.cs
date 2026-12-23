// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The card of a waiting call in a run's view: the plain part comes from the stored arguments and only for an app that reports
/// Dictor's server name; the exact arguments stay in the card either way. Fake app and scripted model only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConfirmationPlainApiTests
{
    private const string Instruction = "Dear team";

    [TestCase(FakeAppPeer.ServerName, true)]
    [TestCase("some-other-app", false)]
    public async Task Only_a_dictor_connection_gets_a_plain_card(string serverName, bool plain)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(peerServerName: serverName);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { instruction = Instruction }));

        var run = await bed.RunAsync("Write it.");

        var card = run.GetProperty("pending").EnumerateArray().Single();
        card.GetProperty("arguments").GetString()!.ShouldContain($"\"instruction\": \"{Instruction}\"");
        var shown = card.GetProperty("plain");
        if (plain)
        {
            shown.GetProperty("template").GetString().ShouldBe(nameof(ConfirmationTemplate.DictorDraft));
            shown.GetProperty("text").GetString().ShouldBe(Instruction);
        }
        else
        {
            shown.ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }
}
