// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Drafts;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;

/// <summary>
/// The steps on Dictor's drafts (scoped, one database context). Everything that reads and then writes runs inside the owner's memory lock,
/// because the questions share the limit of the conversation with the memory's cards.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
/// <param name="locks">Serialises the writing operations of one owner</param>
/// <param name="retention">How long conversations, and with them the steps, live</param>
public sealed class DraftStepStore(RatioDbContext db, TimeProvider clock, MemoryOwnerLocks locks, IConversationRetention retention) : IDraftStepStore
{
    public Task SaveAsync(int ownerId, Guid conversationId, Guid runId, IReadOnlyList<DraftStepSeen> seen, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => SaveCoreAsync(ownerId, conversationId, runId, seen, cancellationToken), cancellationToken);

    private async Task<int> SaveCoreAsync(
        int ownerId, Guid conversationId, Guid runId, IReadOnlyList<DraftStepSeen> seen, CancellationToken cancellationToken)
    {
        foreach (var step in seen)
        {
            var known = await StepsOf(ownerId, step.OrderId).ToListAsync(cancellationToken);
            if (known.Any(row => row.RunId == runId))
            {
                continue;
            }

            db.Add(new DraftStep
            {
                RunId = runId,
                OrderId = step.OrderId,
                OwnerId = ownerId,
                ConversationId = conversationId,
                Kind = KindOf(step, known),
                AtUtc = Now(),
            });
        }

        return await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Guid?> TryAskAsync(int ownerId, Guid conversationId, Guid runId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => TryAskCoreAsync(ownerId, conversationId, runId, cancellationToken), cancellationToken);

    private async Task<Guid?> TryAskCoreAsync(int ownerId, Guid conversationId, Guid runId, CancellationToken cancellationToken)
    {
        if (await CardsAsync(ownerId, conversationId, cancellationToken) >= MemoryLimits.OffersPerConversation || await IsQuietAsync(ownerId, cancellationToken))
        {
            return null;
        }

        var revised = await db.Set<DraftStep>()
            .Where(step => step.RunId == runId && step.OwnerId == ownerId && step.Kind == DraftStepKind.Revised)
            .OrderBy(step => step.OrderId)
            .ToListAsync(cancellationToken);
        foreach (var step in revised)
        {
            var others = await StepsOf(ownerId, step.OrderId).Where(row => row.RunId != runId).ToListAsync(cancellationToken);
            if (step.AskedUtc is not null || others.Any(row => row.AskedUtc is not null) || others.LastOrDefault()?.Kind == DraftStepKind.AskedBack)
            {
                continue;
            }

            step.AskedUtc = Now();
            await db.SaveChangesAsync(cancellationToken);
            return step.OrderId;
        }

        return null;
    }

    public Task MadeRuleAsync(int ownerId, Guid runId, CancellationToken cancellationToken) =>
        db.Set<DraftStep>()
            .Where(step => step.OwnerId == ownerId && step.RunId == runId && step.AskedUtc != null)
            .ExecuteUpdateAsync(set => set.SetProperty(step => step.MadeRule, true), cancellationToken);

    public async Task<IReadOnlyList<DraftMonth>> MonthsAsync(int ownerId, CancellationToken cancellationToken)
    {
        var expired = await retention.ExpiredAtOrBeforeFreshAsync(Now(), cancellationToken);
        var today = MonthOf(Now());
        var shown = Enumerable.Range(0, DraftStepLimits.MonthsShown).Select(back => today.AddMonths(-back))
            .Where(month => expired is null || expired < StartOf(month))
            .ToList();
        if (shown.Count == 0)
        {
            return [];
        }

        var since = StartOf(shown[^1]);
        var steps = db.Set<DraftStep>().AsNoTracking().Where(step => step.OwnerId == ownerId);
        var written = await steps.Where(step => step.Kind == DraftStepKind.Written && step.AtUtc >= since)
            .Select(step => new { step.AtUtc, Revised = steps.Any(later => later.OrderId == step.OrderId && later.Kind == DraftStepKind.Revised) })
            .ToListAsync(cancellationToken);
        var months = written.ToLookup(step => MonthOf(step.AtUtc));
        return shown
            .Select(month => new DraftMonth(month.Year, month.Month, months[month].Count(), months[month].Count(step => step.Revised)))
            .Where(month => month.Written >= DraftStepLimits.MonthMinDrafts)
            .ToList();
    }

    private async Task<int> CardsAsync(int ownerId, Guid conversationId, CancellationToken cancellationToken) =>
        await DraftStepCounts.AskedAsync(db, ownerId, conversationId, cancellationToken)
        + await db.Set<MemoryCandidate>().CountAsync(
            candidate => candidate.OwnerId == ownerId && candidate.Origin == MemoryCandidateOrigin.Proposed && !candidate.IsOwnerFact
                && candidate.ConversationId == conversationId && candidate.OfferedInConversation == conversationId, cancellationToken);

    private async Task<bool> IsQuietAsync(int ownerId, CancellationToken cancellationToken)
    {
        var last = await db.Set<DraftStep>().AsNoTracking()
            .Where(step => step.OwnerId == ownerId && step.AskedUtc != null)
            .OrderByDescending(step => step.AskedUtc)
            .Take(DraftStepLimits.UnansweredInARow)
            .ToListAsync(cancellationToken);
        return last.Count == DraftStepLimits.UnansweredInARow && !last.Any(step => step.MadeRule)
            && last[0].AskedUtc > Now().AddDays(-DraftStepLimits.QuietDays);
    }

    private IQueryable<DraftStep> StepsOf(int ownerId, Guid orderId) =>
        db.Set<DraftStep>().AsNoTracking().Where(step => step.OwnerId == ownerId && step.OrderId == orderId).OrderBy(step => step.AtUtc);

    // The answer to a question of Dictor brings the first draft, although the call is the one that changes an order.
    private static DraftStepKind KindOf(DraftStepSeen seen, IReadOnlyList<DraftStep> known)
    {
        if (!seen.Ready)
        {
            return DraftStepKind.AskedBack;
        }

        return !seen.Revision || (known.Count > 0 && known.All(step => step.Kind == DraftStepKind.AskedBack)) ? DraftStepKind.Written : DraftStepKind.Revised;
    }

    private DateOnly MonthOf(DateTime utc)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, clock.LocalTimeZone));
        return day.AddDays(1 - day.Day);
    }

    private DateTime StartOf(DateOnly month) => TimeZoneInfo.ConvertTimeToUtc(month.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
