// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The memory tables exist in <c>regista_test</c> after the migration, store their enums as text, carry the owner id on every row,
/// and are emptied by the test reset.
/// </summary>
[TestFixture]
[NonParallelizable]
public class MemoryTablesTests
{
    [Test]
    public async Task An_item_and_a_candidate_round_trip_with_their_enums_as_text()
    {
        await TestDatabase.ResetAsync();
        var now = DateTime.UtcNow;
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Rule, Text = "Address customers formally.", OriginQuote = "Kunden immer per Sie.",
                Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
            });
            context.Add(new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Preference, ProposedText = "Keep answers short.", OriginQuote = "kurz bitte",
                Origin = MemoryCandidateOrigin.Proposed, ConversationId = Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting,
                CreatedUtc = now, ExpiresUtc = now.AddDays(90),
            });
            await context.SaveChangesAsync();
        }

        await using var reader = TestDatabase.CreateContext();
        (await reader.Database.SqlQueryRaw<string>("SELECT status AS \"Value\" FROM memory_items").SingleAsync()).ShouldBe("Active");
        (await reader.Database.SqlQueryRaw<string>("SELECT origin AS \"Value\" FROM memory_candidates").SingleAsync()).ShouldBe("Proposed");
        (await reader.Set<MemoryItem>().SingleAsync()).OwnerId.ShouldBe(1);

        await TestDatabase.ResetAsync();
        await using var afterReset = TestDatabase.CreateContext();
        (await afterReset.Set<MemoryItem>().CountAsync()).ShouldBe(0);
        (await afterReset.Set<MemoryCandidate>().CountAsync()).ShouldBe(0);
    }
}
