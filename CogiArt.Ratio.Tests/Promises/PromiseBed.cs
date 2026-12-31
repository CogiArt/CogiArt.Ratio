// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>A test host on the morning of tomorrow with the scripted model; a round is started by the test, not by time.</summary>
internal sealed class PromiseBed : IAsyncDisposable
{
    internal const string Base = "/api/promises";
    internal const string Sentence = "I will send the file to Anna.";
    internal const string Quote = "I will send the file";
    internal const string Free = """{"subjects":[]}""";
    internal static readonly TimeSpan Morning = TimeSpan.FromHours(8);

    private PromiseBed(OrchestrationTestBed bed, ShiftedClock clock) => (Bed, Clock) = (bed, clock);

    internal ShiftedClock Clock { get; }

    internal OrchestrationTestBed Bed { get; }

    internal ScriptedLlm Llm => Bed.PassLlm;

    internal PromiseRunner Runner => Bed.Factory.Services.GetRequiredService<PromiseRunner>();

    internal List<LLMProviderRequest> Requests => Llm.PromiseRequests;

    internal List<LLMProviderRequest> FindRequests => Requests.Where(request => request.SystemPrompt == PromiseInstructions.Find).ToList();

    internal List<LLMProviderRequest> GuardRequests =>
        Requests.Where(request => request.SystemPrompt == PromiseInstructions.Guard).ToList();

    internal int OwnerId
    {
        get
        {
            using var scope = Bed.Factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        }
    }

    internal static async Task<PromiseBed> StartAsync(bool on = true, Action<IServiceCollection>? services = null, bool peer = false)
    {
        var clock = new ShiftedClock();
        clock.MoveTo(1, Morning);
        var bed = new PromiseBed(
            await OrchestrationTestBed.StartAsync(connectPeer: peer, services: collection =>
            {
                collection.RemoveAll<TimeProvider>();
                collection.AddSingleton<TimeProvider>(clock);
                services?.Invoke(collection);
            }),
            clock);
        if (on)
        {
            (await bed.PostAsync(Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        return bed;
    }

    /// <summary>A finder answer with one line for each matter, all on the same quote.</summary>
    internal static string Found(params string[] matters) =>
        JsonSerializer.Serialize(new { promises = matters.Select(matter => new { quote = Quote, what = matter, due = (string?)null }) });

    /// <summary>Scripts the finder's answer; every guard call is answered by <paramref name="guard"/>.</summary>
    internal void Script(string found, string guard = Free) =>
        Llm.PromiseStep = (request, _) => Task.FromResult(
            ScriptedLlm.Text(request.SystemPrompt == PromiseInstructions.Find ? found : guard));

    internal async Task<Guid> SayAsync(string message = Sentence) => await SayAsync([OrchestrationTestBed.Speech(message)]);

    internal async Task<Guid> SayAsync(object[] segments)
    {
        var run = await Bed.RunSegmentsAsync(segments);
        await Bed.IdleAsync();
        var id = run.GetProperty("id").GetGuid();
        await Bed.MemorySettledAsync(id);
        return id;
    }

    internal Task<ReadingAttempt> RoundAsync() => Runner.RunAsync(OwnerId, CancellationToken.None);

    /// <summary>One line for each matter after one round: said in as many messages as the cap on the lines of one message needs.</summary>
    internal async Task ReadLinesAsync(string[] matters)
    {
        var messages = matters.Chunk(PromiseLimits.LinesPerMessage).ToList();
        foreach (var _ in messages)
        {
            await SayAsync();
        }

        var next = 0;
        Llm.PromiseStep = (request, _) => Task.FromResult(
            ScriptedLlm.Text(request.SystemPrompt == PromiseInstructions.Find ? Found(messages[next++]) : Free));
        await RoundAsync();
    }

    internal Task<HttpResponseMessage> PostAsync(string path, object? body = null) =>
        Bed.Client.PostAsync(path, body is null ? null : JsonContent.Create(body));

    internal async Task<JsonElement> StateAsync() => JsonDocument.Parse(await Bed.Client.GetStringAsync(Base)).RootElement.Clone();

    internal async Task<List<JsonElement>> LinesAsync() => (await StateAsync()).GetProperty("lines").EnumerateArray().ToList();

    internal async Task<Guid> LineAsync(string matter) =>
        (await LinesAsync()).Single(line => line.GetProperty("matter").GetString() == matter).GetProperty("id").GetGuid();

    internal async Task<HttpStatusCode> DecideAsync(Guid id, string decision) =>
        (await PostAsync($"{Base}/{id}/decision", new { decision })).StatusCode;

    /// <summary>A finder answer with one line for each matter, due so many days after the day the test clock shows.</summary>
    internal string FoundDue(int inDays, params string[] matters)
    {
        var due = DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime).AddDays(inDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return JsonSerializer.Serialize(new { promises = matters.Select(matter => new { quote = Quote, what = matter, due }) });
    }

    /// <summary>Says one message, reads it and turns the offers on; one line for each matter, due today.</summary>
    internal async Task<Guid> OfferableAsync(params string[] matters)
    {
        var runId = await SayAsync();
        Script(FoundDue(0, matters));
        await RoundAsync();
        (await PostAsync(Base + "/offers/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        return runId;
    }

    /// <summary>The matter of today's offer, or null.</summary>
    internal async Task<string?> OfferAsync()
    {
        var response = await PostAsync(Base + "/offer");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var offer = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("offer");
        return offer.ValueKind == JsonValueKind.Null ? null : offer.GetProperty("matter").GetString();
    }

    internal async Task<HttpStatusCode> AnswerAsync(Guid id, string answer) =>
        (await PostAsync($"{Base}/{id}/offer", new { answer })).StatusCode;

    internal Task TidyAsync() => Bed.Factory.Services.GetRequiredService<PromiseTidy>().TidyAsync(CancellationToken.None);

    public ValueTask DisposeAsync() => Bed.DisposeAsync();
}
