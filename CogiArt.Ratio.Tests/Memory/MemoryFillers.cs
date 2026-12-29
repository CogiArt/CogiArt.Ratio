// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Integration;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// More projects than are all sent with a run, none named by any test sentence, so that the selection decides: by keywords, or with
/// hits for their ids by meaning.
/// </summary>
internal static class MemoryFillers
{
    internal static async Task<IReadOnlyList<Guid>> SeedAsync()
    {
        var ids = new List<Guid>();
        await using var context = TestDatabase.CreateContext();
        var now = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        for (var index = 0; index <= MemoryLimits.SendAllMaxItems; index++)
        {
            ids.Add(Guid.NewGuid());
            context.Add(new MemoryItem
            {
                Id = ids[^1], OwnerId = 1, Kind = MemoryKind.Project, Text = $"Filler {index}.", OriginQuote = "filler",
                Origin = MemoryItemOrigin.OwnerCommand, Status = MemoryItemStatus.Active, CreatedUtc = now, ChangedUtc = now, ReviewUtc = now,
                Keywords = ["zzfiller"],
            });
        }

        await context.SaveChangesAsync();
        return ids;
    }
}
