// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using CogiArt.Ratio.Tests.Integration;
using CogiArt.Ratio.Tests.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// How long conversations live is the owner's setting: while it is not known nothing is hidden or deleted, reads only hide, and only
/// the deletion run removes, stored and held.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionApiTests
{
    private const string StoredAt = "2026-01-10T00:00:00Z";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    private readonly FixedConversationRetention _retention = new(null);

    [SetUp]
    public void Reset() => _retention.Days = null;

    [Test]
    public async Task While_the_time_is_not_known_nothing_is_hidden_or_deleted()
    {
        await using var bed = await OldConversationAsync("now() - interval '9600 hours'");

        (await DeleteExpiredAsync(bed)).ShouldBeFalse();

        (await ListedAsync(bed)).ShouldBe(1);
        (await StoredAsync()).ShouldBe(1);
        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Held().ShouldHaveSingleItem();
    }

    [Test]
    public async Task A_longer_time_chosen_after_the_start_keeps_the_conversation_visible_and_stored()
    {
        await using var bed = await OldConversationAsync();

        _retention.Days = 5;
        (await ListedAsync(bed)).ShouldBe(0);
        (await StoredAsync()).ShouldBe(1);

        _retention.Days = 365;
        (await ListedAsync(bed)).ShouldBe(1);
        (await DeleteExpiredAsync(bed)).ShouldBeTrue();
        (await ListedAsync(bed)).ShouldBe(1);
        (await StoredAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_deletion_run_asks_anew_and_keeps_what_a_just_chosen_longer_time_covers()
    {
        await using var bed = await OldConversationAsync(retention: new JustLengthenedRetention());

        (await DeleteExpiredAsync(bed)).ShouldBeTrue();

        (await ListedAsync(bed)).ShouldBe(0);
        (await StoredAsync()).ShouldBe(1);
        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Held().ShouldHaveSingleItem();
    }

    [Test]
    public async Task The_deletion_run_removes_an_expired_conversation_stored_and_held()
    {
        await using var bed = await OldConversationAsync();
        _retention.Days = 5;

        (await DeleteExpiredAsync(bed)).ShouldBeTrue();

        (await StoredAsync()).ShouldBe(0);
        bed.Factory.Services.GetRequiredService<OrchestrationRunStore>().Held().ShouldBeEmpty();
    }

    [TestCase(5)]
    [TestCase(365)]
    public async Task The_boundary_is_exact_to_the_moment(int days)
    {
        await using var bed = await OldConversationAsync($"'{StoredAt}'::timestamptz");
        var store = bed.Factory.Services.GetRequiredService<OrchestrationRunStore>();
        var state = store.Held().ShouldHaveSingleItem();
        var boundary = DateTimeOffset.Parse(StoredAt, System.Globalization.CultureInfo.InvariantCulture).AddDays(days);
        var clock = new ManualClock(boundary.AddMicroseconds(-1));
        var reading = new OrchestrationRunStore(clock, _retention);
        reading.Restore(state);
        var archive = new ConversationArchive(
            bed.Factory.Services.GetRequiredService<IServiceScopeFactory>(), store,
            bed.Factory.Services.GetRequiredService<ActionRecordArchive>(), clock, _retention, NullLogger<ConversationArchive>.Instance);
        _retention.Days = days;

        reading.AllConversations(state.OwnerId).Count.ShouldBe(1);
        (await archive.DeleteExpiredAsync(CancellationToken.None)).ShouldBeTrue();
        (await StoredAsync()).ShouldBe(1);
        store.Held().Count.ShouldBe(1);

        clock.Now = boundary;
        reading.AllConversations(state.OwnerId).ShouldBeEmpty();
        (await archive.DeleteExpiredAsync(CancellationToken.None)).ShouldBeTrue();
        (await StoredAsync()).ShouldBe(0);
        store.Held().ShouldBeEmpty();
    }

    [Test]
    public async Task The_keeper_tries_again_soon_while_the_time_is_not_known_and_daily_afterwards()
    {
        await using var bed = await OldConversationAsync();
        var clock = new RecordingTimerClock();
        using var keeper = new ConversationKeeper(
            bed.Factory.Services.GetRequiredService<IConversationArchive>(),
            bed.Factory.Services.GetRequiredService<IActionRecordArchive>(), 
            bed.Factory.Services.GetRequiredService<PromiseTidy>(), clock, NullLogger<ConversationKeeper>.Instance);
        await keeper.StartAsync(CancellationToken.None);
        await UntilAsync(() => Task.FromResult(clock.Period == ConversationKeeper.UnknownRetentionRetry));

        _retention.Days = 5;
        clock.Fire();

        await UntilAsync(async () => await StoredAsync() == 0 && clock.Period == TimeSpan.FromDays(1));
        await keeper.StopAsync(CancellationToken.None);
    }

    private static async Task UntilAsync(Func<Task<bool>> reached)
    {
        var deadline = DateTime.UtcNow + WaitLimit;
        while (!await reached())
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, "the keeper did not get there");
            await Task.Delay(TimeSpan.FromMilliseconds(25));
        }
    }

    private async Task<OrchestrationTestBed> OldConversationAsync(
        string lastMessage = "now() - interval '240 hours'", IConversationRetention? retention = null)
    {
        var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: services =>
        {
            services.RemoveAll<IConversationRetention>();
            services.AddSingleton(retention ?? _retention);
        });
        await bed.RunAsync("Old");
        await bed.RestartAsync();
        await using var context = TestDatabase.CreateContext();
        var statement = "UPDATE conversation_runs SET last_message_utc = " + lastMessage;
        await context.Database.ExecuteSqlRawAsync(statement);
        await bed.RestartAsync();
        return bed;
    }

    private static Task<bool> DeleteExpiredAsync(OrchestrationTestBed bed) =>
        bed.Factory.Services.GetRequiredService<IConversationArchive>().DeleteExpiredAsync(CancellationToken.None);

    private static async Task<int> ListedAsync(OrchestrationTestBed bed) =>
        (await bed.Client.GetFromJsonAsync<JsonElement>("/api/conversations")).GetProperty("conversations").GetArrayLength();

    private static async Task<int> StoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM conversation_runs").ToListAsync())[0];
    }
}
