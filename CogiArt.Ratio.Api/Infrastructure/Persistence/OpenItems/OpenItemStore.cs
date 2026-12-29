// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;

/// <summary>
/// The followed lines in the database. The owner's click always wins over a read under way: every end and every return to open is written
/// only where the line still stands as it was read. An ended line is deleted only after a read of its app that no longer lists it as open, a note
/// also only when it is too old for the lists, so what the owner put away does not come back.
/// </summary>
/// <param name="context">Ratio's database</param>
/// <param name="clock">The time source</param>
public sealed class OpenItemStore(RatioDbContext context, TimeProvider clock) : IOpenItemStore
{
    public async Task<IReadOnlyList<OpenItem>> ListAsync(int ownerId, CancellationToken cancellationToken) =>
        await Of(ownerId).AsNoTracking().ToListAsync(cancellationToken);

    public async Task NoteAsync(int ownerId, IReadOnlyList<SourceRead> reads, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var known = (await ListAsync(ownerId, cancellationToken)).ToDictionary(item => (item.Source, item.ExternalId));
        foreach (var read in reads.Where(read => read.State == OpenItemReadState.Read))
        {
            foreach (var entry in read.Entries)
            {
                var item = known.GetValueOrDefault((read.Source, entry.ExternalId));
                if (entry.State == SourceEntryState.Open)
                {
                    await OpenAsync(ownerId, read.Source, entry, item, now, cancellationToken);
                }
                else if (entry.State == SourceEntryState.Ended && item is { End: null })
                {
                    await EndAsync(Of(ownerId).Where(row => row.Id == item.Id && row.End == null), OpenItemEnd.ReadDone, now, cancellationToken);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await EndAsync(Of(ownerId).Where(row => row.End == null && row.ExpiresUtc <= now), OpenItemEnd.Expired, now, cancellationToken);
        var gone = now.AddDays(-OpenItemLimits.EndedShownDays);
        var unlisted = gone.AddDays(-OpenItemLimits.NotesReceivedWithinDays);
        foreach (var source in reads.Where(read => read.State == OpenItemReadState.Read).Select(read => read.Source))
        {
            await Of(ownerId)
                .Where(row => row.Source == source && row.End != null && row.EndedUtc < gone && row.LastOpenUtc < gone
                    && (row.Source != OpenItemSource.Auditus || row.CreatedUtc < unlisted))
                .ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<OpenItemOutcome> DecideAsync(int ownerId, Guid itemId, OpenItemDecision decision, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var item = Of(ownerId).Where(row => row.Id == itemId);
        var untouched = now.AddDays(OpenItemLimits.UntouchedDays);
        var byDeadline = ExpiryOf(await item.Select(row => row.DueOn).FirstOrDefaultAsync(cancellationToken), now);
        var again = byDeadline > untouched ? byDeadline : untouched;
        var changed = decision == OpenItemDecision.Undo
            ? await item.Where(row => row.End != null && row.End != OpenItemEnd.ReadDone)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(row => row.End, (OpenItemEnd?)null)
                        .SetProperty(row => row.EndedUtc, (DateTime?)null)
                        .SetProperty(row => row.ExpiresUtc, again),
                    cancellationToken)
            : await EndAsync(
                item.Where(row => row.End == null),
                decision == OpenItemDecision.Done ? OpenItemEnd.DoneByOwner : OpenItemEnd.NotNeeded,
                now,
                cancellationToken);
        if (changed > 0)
        {
            return OpenItemOutcome.Decided;
        }

        return await item.AnyAsync(cancellationToken) ? OpenItemOutcome.NotAllowed : OpenItemOutcome.NotFound;
    }

    private static Task<int> EndAsync(IQueryable<OpenItem> rows, OpenItemEnd end, DateTime now, CancellationToken cancellationToken) =>
        rows.ExecuteUpdateAsync(
            set => set.SetProperty(row => row.End, (OpenItemEnd?)end).SetProperty(row => row.EndedUtc, (DateTime?)now), cancellationToken);

    private static DateTime ExpiryOf(DateOnly? dueOn, DateTime now) =>
        dueOn is { } day
            ? day.AddDays(Math.Min(OpenItemLimits.AfterDueDays, DateOnly.MaxValue.DayNumber - day.DayNumber)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            : now.AddDays(OpenItemLimits.UntouchedDays);

    private async Task OpenAsync(
        int ownerId, OpenItemSource source, SourceEntry entry, OpenItem? item, DateTime now, CancellationToken cancellationToken)
    {
        var expires = ExpiryOf(entry.DueOn, now);
        if (item is null)
        {
            if (expires > now)
            {
                context.Add(new OpenItem
                {
                    Id = Guid.NewGuid(),
                    OwnerId = ownerId,
                    Source = source,
                    ExternalId = entry.ExternalId,
                    CreatedUtc = entry.CreatedUtc,
                    DueOn = entry.DueOn,
                    LastOpenUtc = now,
                    ExpiresUtc = expires,
                });
            }

            return;
        }

        var row = Of(ownerId).Where(stored => stored.Id == item.Id);
        await row.ExecuteUpdateAsync(set => set.SetProperty(stored => stored.LastOpenUtc, now), cancellationToken);
        if (item.DueOn != entry.DueOn)
        {
            await row.ExecuteUpdateAsync(
                set => set.SetProperty(stored => stored.DueOn, entry.DueOn).SetProperty(stored => stored.ExpiresUtc, expires), cancellationToken);
        }

        if (item.End == OpenItemEnd.ReadDone)
        {
            await row.Where(stored => stored.End == OpenItemEnd.ReadDone).ExecuteUpdateAsync(
                set => set.SetProperty(stored => stored.End, (OpenItemEnd?)null)
                    .SetProperty(stored => stored.EndedUtc, (DateTime?)null)
                    .SetProperty(stored => stored.ExpiresUtc, expires),
                cancellationToken);
        }
    }

    private IQueryable<OpenItem> Of(int ownerId) => context.Set<OpenItem>().Where(row => row.OwnerId == ownerId);
}
