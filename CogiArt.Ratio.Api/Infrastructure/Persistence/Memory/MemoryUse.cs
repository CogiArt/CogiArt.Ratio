// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// Writes the use of items in one statement, so two runs never lose a count; the change date stays untouched.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
public sealed class MemoryUse(RatioDbContext db, TimeProvider clock) : IMemoryUse
{
    public async Task NoteAsync(int ownerId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
        {
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        await db.Set<MemoryItem>()
            .Where(item => item.OwnerId == ownerId && itemIds.Contains(item.Id))
            .ExecuteUpdateAsync(
                set => set.SetProperty(item => item.LastUsedUtc, (DateTime?)now).SetProperty(item => item.UseCount, item => item.UseCount + 1),
                cancellationToken);
    }
}
