// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Tests.Integration;
using Klacks.Regista.Tests.Orchestration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// A session opened with a recovery code may read a run, but the run view carries no memory part for it (the memory overview refuses it
/// the same way): state None, empty lists, flags false. A normal session gets the whole memory part.
/// </summary>
[TestFixture]
[NonParallelizable]
public class RestrictedSessionRunViewTests
{
    [Test]
    public async Task A_restricted_session_gets_no_memory_part_and_a_normal_session_does()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await AddActiveItemAsync("Address customers formally.");
        bed.PassLlm.Steps.Enqueue(_ => ScriptedLlm.Text(
            "{\"entries\":[{\"kind\":\"Preference\",\"text\":\"Keep answers short.\",\"quote\":\"Antworte bitte kurz\",\"command\":false}]}"));

        var run = await bed.RunAsync("Antworte bitte kurz.");
        var runId = run.GetProperty("id").GetGuid();
        var normal = (await bed.MemorySettledAsync(runId)).GetProperty("memory");
        normal.GetProperty("activeItems").GetArrayLength().ShouldBe(1);
        normal.GetProperty("offered").GetArrayLength().ShouldBe(1);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync("UPDATE owner_session SET recovery_restricted = TRUE");
        }

        (await bed.Client.GetAsync("/api/memory")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var restricted = (await bed.ReadAsync(runId)).GetProperty("memory");

        restricted.GetProperty("state").GetString().ShouldBe(nameof(RunMemoryState.None));
        restricted.GetProperty("activeItems").GetArrayLength().ShouldBe(0);
        restricted.GetProperty("offered").GetArrayLength().ShouldBe(0);
        restricted.GetProperty("stored").GetArrayLength().ShouldBe(0);
        restricted.GetProperty("mayContradict").GetArrayLength().ShouldBe(0);
        restricted.GetProperty("capReached").GetBoolean().ShouldBeFalse();
        restricted.GetProperty("incomplete").GetBoolean().ShouldBeFalse();
        restricted.GetProperty("commandDiscarded").GetBoolean().ShouldBeFalse();
    }

    private static async Task AddActiveItemAsync(string text)
    {
        var now = DateTime.UtcNow;
        await using var context = TestDatabase.CreateContext();
        context.Add(new MemoryItem
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Kind = MemoryKind.Rule, Text = text, OriginQuote = "Original: " + text,
            Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
        });
        await context.SaveChangesAsync();
    }
}
