// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Tests.Orchestration;
using CogiArt.Ratio.Tests.Reading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Habits;

/// <summary>A test host with the scripted model and the steps the habit tests share; a reading is started by the test, not by time.</summary>
internal sealed class HabitBed : IAsyncDisposable
{
    internal const string Base = "/api/memory/habits";
    internal const string Sentence = "Normally the owner grants 5 percent.";
    internal const string Shown = "Gewährt normalerweise 5 Prozent.";
    internal static readonly string[] FirstThree = ["m001", "m002", "m003"];

    private Task _during = Task.CompletedTask;

    private HabitBed(OrchestrationTestBed bed, ShiftedClock clock) => (Bed, Clock) = (bed, clock);

    internal ShiftedClock Clock { get; }

    internal OrchestrationTestBed Bed { get; }

    internal ScriptedLlm Llm => Bed.PassLlm;

    internal HabitRunner Runner => Bed.Factory.Services.GetRequiredService<HabitRunner>();

    internal List<LLMProviderRequest> Requests => Llm.HabitRequests;

    internal int OwnerId
    {
        get
        {
            using var scope = Bed.Factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        }
    }

    /// <summary>The habit the search names, by default one on the first three messages.</summary>
    internal string FindAnswer { get; set; } = Found(Sentence, FirstThree);

    /// <summary>Whether the search answer comes back marked as cut at the output cap.</summary>
    internal bool FindIsCut { get; set; }

    /// <summary>The guard's answer; null is clear for every message.</summary>
    internal Func<int, string?>? GuardAnswer { get; set; }

    internal string KindAnswer { get; set; } = """{"kind":"Preference","keywords":[]}""";

    internal string SentenceAnswer { get; set; } = JsonSerializer.Serialize(new { sentence = Shown });

    /// <summary>Runs inside every call, before it is answered.</summary>
    internal Func<LLMProviderRequest, Task>? During { get; set; }

    /// <param name="on">Whether the owner turned the reading on</param>
    /// <param name="messages">How many messages of conversations of their own were said before</param>
    internal static async Task<HabitBed> StartAsync(bool on = true, int messages = 3)
    {
        var clock = new ShiftedClock();
        var bed = new HabitBed(
            await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
            {
                collection.RemoveAll<TimeProvider>();
                collection.AddSingleton<TimeProvider>(clock);
            }),
            clock);
        bed.Llm.HabitStep = async (request, _) =>
        {
            bed._during = bed.During?.Invoke(request) ?? Task.CompletedTask;
            await bed._during;
            return bed.Answer(request) switch
            {
                null => new LLMProviderResponse { Success = false },
                { } text when bed.FindIsCut && request.SystemPrompt == HabitInstructions.Find => new LLMProviderResponse { Content = text, Success = true, OutputTruncated = true },
                { } text => ScriptedLlm.Text(text),
            };
        };
        for (var number = 1; number <= messages; number++)
        {
            await bed.SayAsync($"Customer {number} gets 5 percent.");
        }

        if (on)
        {
            (await bed.PostAsync(Base + "/on")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        return bed;
    }

    internal static string Found(string sentence, params string[] messages) => Found((sentence, messages));

    internal static string Found(params (string Sentence, string[] Messages)[] habits) =>
        JsonSerializer.Serialize(new { habits = habits.Select(habit => new { rule = habit.Sentence, point = "5 percent", messages = habit.Messages }) });

    internal static string Clear(int messages) =>
        JsonSerializer.Serialize(new { messages = Enumerable.Repeat("none", messages), sentence = "none", relation = "none", item = (string?)null });

    internal List<LLMProviderRequest> RequestsOf(string instruction) =>
        Requests.Where(request => request.SystemPrompt == instruction).ToList();

    internal async Task<Guid> SayAsync(string message) => await SayAsync([OrchestrationTestBed.Speech(message)]);

    internal async Task<Guid> SayAsync(object[] segments)
    {
        var run = await Bed.RunSegmentsAsync(segments);
        await Bed.IdleAsync();
        var id = run.GetProperty("id").GetGuid();
        await Bed.MemorySettledAsync(id);
        return id;
    }

    internal Task<ReadingAttempt> ReadAsync() => Runner.RunAsync(OwnerId, CancellationToken.None);

    /// <summary>Two readings: the first finds the habit, the second finds it again and shows it.</summary>
    internal async Task<JsonElement> ShowAsync()
    {
        (await ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        (await ReadAsync()).ShouldBe(ReadingAttempt.Completed);
        return (await ShownAsync()).ShouldHaveSingleItem();
    }

    /// <summary>What the service does for the owner at 00:30, so many days ahead.</summary>
    internal Task<ReadingAttempt> ServiceAsync(int daysAhead)
    {
        Clock.MoveToNight(daysAhead);
        return Bed.Factory.Services.GetRequiredService<HabitWorker>().TryReadAsync(OwnerId, CancellationToken.None);
    }

    internal Task<HttpResponseMessage> PostAsync(string path, object? body = null) =>
        Bed.Client.PostAsync(path, body is null ? null : JsonContent.Create(body));

    internal async Task<JsonElement> GetAsync(string path = Base) =>
        JsonDocument.Parse(await Bed.Client.GetStringAsync(path)).RootElement.Clone();

    internal async Task<List<JsonElement>> ShownAsync() => (await GetAsync()).GetProperty("habits").EnumerateArray().ToList();

    internal async Task<HttpStatusCode> NoAsync(Guid id, string reason) => (await PostAsync($"{Base}/{id}/no", new { reason })).StatusCode;

    internal Task DeleteConversationAsync(Guid runId) => Bed.Client.DeleteAsync($"/api/conversations/{runId}");

    internal Task DuringEndedAsync() => _during;

    /// <summary>A cancelled reading leaves its call at once; what the test does inside that call still has to end before the next test.</summary>
    public async ValueTask DisposeAsync()
    {
        await _during;
        await Bed.DisposeAsync();
    }

    private string? Answer(LLMProviderRequest request) => request.SystemPrompt switch
    {
        HabitInstructions.Find => FindAnswer,
        HabitInstructions.Guard => GuardAnswer is null ? Clear(Listed(request)) : GuardAnswer(Listed(request)),
        HabitInstructions.Kind => KindAnswer,
        _ => SentenceAnswer,
    };

    private static int Listed(LLMProviderRequest request) =>
        request.Message.Split("\n\n")[1].Split('\n').Length - 1;
}
