// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// What a model in the cloud would get of the owner's own values, read from the wire behind the library's real factory and client: the
/// run in every round and the memory pass. The owner sees the real values all the same, and a call with an invented code never runs.
/// </summary>
[TestFixture]
[NonParallelizable]
public partial class CloudModelMaskingApiTests
{
    private const string Name = "Zzanna Muster";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";
    private const string InventedCode = "XNAME-0099";

    private readonly RecordingCloudModel _model = new();
    private readonly SwitchableCallNameReader _house = new();

    [SetUp]
    public void Clear()
    {
        _model.Sent.Clear();
        _model.Steps.Clear();
        (_house.CallName, _house.Unreachable) = (null, false);
    }

    [Test]
    public async Task What_the_owner_says_while_getting_to_know_reaches_no_model_and_shows_to_the_owner()
    {
        await using var bed = await StartAsync(connectPeer: false);
        _model.Steps.Enqueue(RecordingCloudModel.Text("Hallo. Wie soll ich dich nennen?"));
        _model.Steps.Enqueue(RecordingCloudModel.Text("XNAME-0001, freut mich. " + TownQuestion));
        _model.Steps.Enqueue(RecordingCloudModel.Text("XADDR-0001 Musterfeld."));

        var first = Id(await bed.RunAsync("Hallo"));
        await bed.MemorySettledAsync(first);
        var second = Id(await bed.RunAsync(Name, first));
        var named = await bed.MemorySettledAsync(second);
        var third = Id(await bed.RunAsync("3997 Musterfeld", second));
        var placed = await bed.MemorySettledAsync(third);

        named.ToString().ShouldContain(Name + ", freut mich.");
        placed.ToString().ShouldContain("3997 Musterfeld.");
        _model.Sent.Count.ShouldBeGreaterThan(3);
        _model.AllSent.ShouldContain("XNAME-0001");
        _model.AllSent.ShouldContain("Musterfeld");
        foreach (var value in new[] { "Zzanna", "Muster ", "Muster\"", "3997" })
        {
            _model.AllSent.ShouldNotContain(value);
        }
    }

    [Test]
    public async Task A_call_with_an_invented_code_reaches_no_app_and_makes_no_card()
    {
        await using var bed = await StartAsync(connectPeer: true);
        _model.Steps.Enqueue(RecordingCloudModel.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = InventedCode }));
        _model.Steps.Enqueue(RecordingCloudModel.Call(OrchestrationTestBed.Key(FakeAppPeer.CreateDraftTool), new { text = "An " + InventedCode }));
        _model.Steps.Enqueue(RecordingCloudModel.Text("Wen meinst du?"));

        var run = await bed.RunAsync("Schreib den Brief");

        run.GetProperty("status").GetString().ShouldBe(nameof(OrchestrationRunStatus.Answered), run.ToString());
        bed.Peer!.CalledTools.ShouldBeEmpty();
        run.GetProperty("pending").GetArrayLength().ShouldBe(0);
        _model.AllSent.ShouldContain("holds a code that stands for nothing");
    }

    [Test]
    public async Task An_app_gets_the_real_value_and_the_model_its_code()
    {
        _house.CallName = Name;
        await using var bed = await StartAsync(connectPeer: true);
        string? asked = null;
        bed.Peer!.OnCall = request =>
        {
            asked = JsonSerializer.Serialize(request.Arguments);
            return FakeAppPeer.Text($"{{\"from\":\"{Name}\",\"jobId\":\"7f1c2d3e-4b5a-4c6d-8e7f-9012ab34cd56\",\"at\":\"2027-01-02T08:15:30.1234567Z\"}}");
        };
        _model.Steps.Enqueue(RecordingCloudModel.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = "XNAME-0001" }));
        _model.Steps.Enqueue(RecordingCloudModel.Text("Fertig."));

        await bed.RunAsync("Was habe ich geschrieben?");

        asked.ShouldNotBeNull().ShouldContain(Name);
        _model.AllSent.ShouldNotContain("Zzanna");
        _model.AllSent.ShouldContain("7f1c2d3e-4b5a-4c6d-8e7f-9012ab34cd56");
        _model.AllSent.ShouldContain("2027-01-02T08:15:30.1234567Z");
    }

    [Test]
    public async Task A_job_id_that_ends_in_figures_alone_comes_back_whole_to_the_app()
    {
        const string JobId = "7f1c2d3e-4b5a-4c6d-8e7f-901234567890";
        await using var bed = await StartAsync(connectPeer: true);
        string? asked = null;
        bed.Peer!.OnCall = request =>
        {
            asked = JsonSerializer.Serialize(request.Arguments);
            return FakeAppPeer.Text($"{{\"jobId\":\"{JobId}\"}}");
        };
        _model.Steps.Enqueue(RecordingCloudModel.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = "open" }));
        _model.Steps.Enqueue(RecordingCloudModel.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool), new { filter = "7f1c2d3e-4b5a-4c6d-8e7f-XREF-0001" }));
        _model.Steps.Enqueue(RecordingCloudModel.Text("Fertig."));

        await bed.RunAsync("Ist der Auftrag fertig?");

        asked.ShouldNotBeNull().ShouldContain(JobId);
    }

    [Test]
    public async Task Ratios_own_texts_hold_nothing_that_is_replaced()
    {
        await using var bed = await StartAsync(connectPeer: true);

        await bed.MemorySettledAsync(Id(await bed.RunAsync("Hallo")));

        _model.Sent.Count.ShouldBeGreaterThan(0);
        Code().Matches(_model.AllSent).Select(match => match.Value).ShouldBeEmpty();
    }

    [Test]
    public async Task A_house_that_never_answered_stops_the_run_before_anything_is_sent()
    {
        _house.Unreachable = true;
        await using var bed = await StartAsync(connectPeer: false);

        var run = await bed.RunAsync("Hallo");

        run.GetProperty("stopReason").GetString().ShouldBe(nameof(OrchestrationStopReason.OwnValuesUnknown));
        _model.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task The_last_name_of_the_house_counts_while_it_does_not_answer_and_a_removed_one_no_longer()
    {
        _house.CallName = Name;
        await using var bed = await StartAsync(connectPeer: false);
        var source = bed.Factory.Services.GetRequiredService<ILlmMaskValueSource>();

        (await source.ReadAsync(CancellationToken.None)).ShouldBe([new LlmMaskValue(LlmMaskKind.Name, Name)]);
        _house.Unreachable = true;
        (await source.ReadAsync(CancellationToken.None)).ShouldBe([new LlmMaskValue(LlmMaskKind.Name, Name)]);
        (_house.CallName, _house.Unreachable) = (null, false);
        (await source.ReadAsync(CancellationToken.None)).ShouldNotBeNull().ShouldBeEmpty();
    }

    [Test]
    public async Task A_name_kept_in_the_memory_counts_without_its_conversation()
    {
        await using var bed = await StartAsync(connectPeer: false);
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Preference, Text = "Heisst Zzanna.", OriginQuote = "Ich heisse Zzanna",
                Status = MemoryItemStatus.Active, IsOwnerFact = true, AboutField = AboutOwnerField.Name, CreatedUtc = DateTime.UtcNow, ChangedUtc = DateTime.UtcNow, ReviewUtc = DateTime.UtcNow.AddDays(1),
            });
            await context.SaveChangesAsync();
        }

        await bed.RunAsync("Hallo");

        _model.AllSent.ShouldContain("XNAME-0001");
        _model.AllSent.ShouldNotContain("Zzanna");
    }

    [TestCase("3999 Bern", "Lives in Bern.", "Wo liegt 3999 Bern?")]
    [TestCase("in Bern", "Home town: 3999 Bern", "Hallo")]
    public async Task A_postal_code_kept_in_the_memory_counts_without_its_conversation(string quote, string text, string message)
    {
        await using var bed = await StartAsync(connectPeer: false);
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Preference, Text = text, OriginQuote = quote,
                Status = MemoryItemStatus.Active, IsOwnerFact = true, AboutField = AboutOwnerField.Town, CreatedUtc = DateTime.UtcNow, ChangedUtc = DateTime.UtcNow, ReviewUtc = DateTime.UtcNow.AddDays(1),
            });
            await context.SaveChangesAsync();
        }

        await bed.RunAsync(message);

        _model.AllSent.ShouldContain("XADDR-0001 Bern");
        _model.AllSent.ShouldNotContain("3999");
    }

    [Test]
    public async Task The_postal_code_of_the_owner_stays_an_amount_and_a_year_where_it_is_one()
    {
        await using var bed = await StartAsync(connectPeer: false);
        _model.Steps.Enqueue(RecordingCloudModel.Text(TownQuestion));
        var first = await bed.RunAsync("Lerne mich kennen");

        await bed.RunAsync("2000 Neuenburg. Rechne CHF 2000 und 2000.50 zusammen, im Jahr 2000 war es anders.", Id(first));

        _model.AllSent.ShouldContain("XADDR-0001 Neuenburg. Rechne CHF 2000 und 2000.50 zusammen, im Jahr 2000 war es anders.");
    }

    private async Task<OrchestrationTestBed> StartAsync(bool connectPeer)
    {
        var bed = await OrchestrationTestBed.StartAsync(connectPeer: connectPeer, services: services =>
        {
            _model.Register(services);
            services.RemoveAll<IAboutMeReader>();
            services.AddSingleton<IAboutMeReader>(_house);
        });
        await RecordingCloudModel.ChooseAsync(bed.Client);
        return bed;
    }

    private static Guid Id(JsonElement run) => run.GetProperty("id").GetGuid();

    [GeneratedRegex(@"X[A-Z]{2,5}-\d{4}")]
    private static partial Regex Code();
}
