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

    [Test]
    public async Task Keywords_round_trip_on_items_and_candidates()
    {
        await TestDatabase.ResetAsync();
        var now = DateTime.UtcNow;
        string[] keywords = ["Atlas", "Spitex Zürich"];
        await using (var context = TestDatabase.CreateContext())
        {
            context.Add(new MemoryItem
            {
                Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Project, Text = "Project Atlas.", OriginQuote = "Projekt Atlas",
                Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
                Keywords = [.. keywords],
            });
            context.Add(new MemoryCandidate
            {
                Id = Guid.NewGuid(), OwnerId = 1, Kind = MemoryKind.Project, ProposedText = "Project Atlas.", OriginQuote = "Projekt Atlas",
                Origin = MemoryCandidateOrigin.Proposed, ConversationId = Guid.NewGuid(), Status = MemoryCandidateStatus.Waiting,
                CreatedUtc = now, ExpiresUtc = now.AddDays(90), Keywords = [.. keywords],
            });
            await context.SaveChangesAsync();
        }

        await using var reader = TestDatabase.CreateContext();
        (await reader.Set<MemoryItem>().SingleAsync()).Keywords.ShouldBe(keywords);
        (await reader.Set<MemoryCandidate>().SingleAsync()).Keywords.ShouldBe(keywords);
    }

    [Test]
    public async Task A_row_written_without_keywords_reads_back_empty()
    {
        await TestDatabase.ResetAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO memory_items (id, owner_id, kind, text, origin_quote, origin, status, created_utc, changed_utc, review_utc) " +
                "VALUES (gen_random_uuid(), 1, 'Rule', 'Rule.', 'Rule', 'OwnerCommand', 'Active', now(), now(), now())");
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO memory_candidates (id, owner_id, kind, proposed_text, origin_quote, origin, conversation_id, status, created_utc, expires_utc) " +
                "VALUES (gen_random_uuid(), 1, 'Rule', 'Rule.', 'Rule', 'Proposed', gen_random_uuid(), 'Waiting', now(), now())");
        }

        await using var reader = TestDatabase.CreateContext();
        (await reader.Set<MemoryItem>().SingleAsync()).Keywords.ShouldBeEmpty();
        (await reader.Set<MemoryCandidate>().SingleAsync()).Keywords.ShouldBeEmpty();
    }
}
