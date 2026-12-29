// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>A test host with the scripted model and the steps the reading tests share; the reading is started by the test, not by time.</summary>
internal sealed class ReadingBed : IAsyncDisposable
{
    internal const string Base = "/api/memory/long-turns";
    internal const string NoMatter = """{"matters":[]}""";
    internal const string Clear = """{"messages":["none"],"sentence":"none","relation":"none","item":null}""";

    private ReadingBed(OrchestrationTestBed bed, ShiftedClock clock) => (Bed, Clock) = (bed, clock);

    internal ShiftedClock Clock { get; }

    internal OrchestrationTestBed Bed { get; }

    internal ScriptedLlm Llm => Bed.PassLlm;

    internal LongTurnReadingRunner Runner => Bed.Factory.Services.GetRequiredService<LongTurnReadingRunner>();

    internal List<LLMProviderRequest> Requests => Llm.ReadingRequests;

    internal List<LLMProviderRequest> SecondRequests =>
        Requests.Where(request => request.SystemPrompt == ReadingInstructions.SecondQuestion).ToList();

    internal int OwnerId
    {
        get
        {
            using var scope = Bed.Factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<ICurrentOwnerId>().Value;
        }
    }

    internal static async Task<ReadingBed> StartAsync(bool on = true, Action<IServiceCollection>? services = null)
    {
        var clock = new ShiftedClock();
        var bed = new ReadingBed(
            await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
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

    /// <summary>A first answer naming one matter for each given message number.</summary>
    internal static string Matters(params (int Message, string Matter)[] matters) =>
        JsonSerializer.Serialize(new
        {
            matters = matters.Select(entry => new { message = $"m{entry.Message:000}", matter = entry.Matter, turn = "Year" }),
        });

    /// <summary>Scripts the first call's answer; every second question is answered by <paramref name="second"/> (default clear).</summary>
    internal void Script(string first, string second = Clear) =>
        Llm.ReadingStep = (request, _) => Task.FromResult(
            ScriptedLlm.Text(request.SystemPrompt == ReadingInstructions.LongTurns ? first : second));

    internal async Task<Guid> SayAsync(string message)
    {
        var run = await Bed.RunAsync(message);
        await Bed.IdleAsync();
        var id = run.GetProperty("id").GetGuid();
        await Bed.MemorySettledAsync(id);
        return id;
    }

    internal Task<ReadingAttempt> ReadAsync() => Runner.RunAsync(OwnerId, CancellationToken.None);

    /// <summary>What the service does for the owner at 00:30, so many days ahead.</summary>
    internal Task<ReadingAttempt> ServiceAsync(int daysAhead)
    {
        Clock.MoveToNight(daysAhead);
        return Bed.Factory.Services.GetRequiredService<LongTurnReadingWorker>().TryReadAsync(OwnerId, CancellationToken.None);
    }

    internal Task<HttpResponseMessage> PostAsync(string path, object? body = null) =>
        Bed.Client.PostAsync(path, body is null ? null : JsonContent.Create(body));

    internal async Task<JsonElement> GetAsync(string path) =>
        JsonDocument.Parse(await Bed.Client.GetStringAsync(path)).RootElement.Clone();

    internal async Task<List<JsonElement>> GuessesAsync() =>
        (await GetAsync(Base + "/guesses")).GetProperty("guesses").EnumerateArray().ToList();

    internal static async Task<int> CountAsync(string table, string where = "true")
    {
        await using var context = TestDatabase.CreateContext();
        var statement = $"SELECT count(*)::int AS \"Value\" FROM {table} WHERE {where}";
        return (await context.Database.SqlQueryRaw<int>(statement).ToListAsync())[0];
    }

    internal static async Task<T> ScalarAsync<T>(string select)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Database.SqlQueryRaw<T>(select).ToListAsync())[0];
    }

    internal static async Task ExecuteAsync(string statement)
    {
        await using var context = TestDatabase.CreateContext();
        await context.Database.ExecuteSqlRawAsync(statement);
    }

    /// <summary>Makes the earlier readings old enough for the next one.</summary>
    /// <remarks>The owner and the consent age with them, as readings before the owner do not count.</remarks>
    internal static Task AgeReadingsAsync(int days = 8) =>
        ExecuteAsync(
            $"UPDATE memory_readings SET started_utc = started_utc - interval '{days} days'; "
            + $"UPDATE owner_account SET created_utc = created_utc - interval '{days} days'; "
            + $"UPDATE memory_long_turn_switches SET owner_created_utc = owner_created_utc - interval '{days} days'");

    public ValueTask DisposeAsync() => Bed.DisposeAsync();
}
