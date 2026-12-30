// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>The column of the heard mark has its default in the database: a version that does not know it still inserts after a rollback.</summary>
[TestFixture]
[NonParallelizable]
public class HeardCandidateColumnTests
{
    [Test]
    public async Task An_insert_that_does_not_name_the_column_stores_false()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();

        await context.Database.ExecuteSqlRawAsync(
            "INSERT INTO memory_candidates (id, owner_id, kind, proposed_text, origin_quote, origin, conversation_id, status, created_utc, expires_utc) " +
            "VALUES (gen_random_uuid(), 1, 'Rule', 'Keep answers short.', 'merk dir', 'Proposed', gen_random_uuid(), 'Waiting', now(), now())");

        (await context.Database.SqlQueryRaw<bool>("SELECT heard AS \"Value\" FROM memory_candidates").ToListAsync()).ShouldBe([false]);
    }
}
