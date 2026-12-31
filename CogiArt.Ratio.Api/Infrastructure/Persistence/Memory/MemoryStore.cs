// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// The memory tables of Ratio's database (scoped, one database context) and the only code that sets an item active: text 1-300
/// characters, no duplicate of an active text (over every kind), the always-on items (preference, rule) within the items block cap and the anchored items (project, decision) within their own count cap, keywords that fit the kind, a changed text that was not typed or dictated making the item's origin pasted (never back), a waiting candidate marked Accepted or Changed, a
/// replaced item withdrawn with the id of its successor, all in one save. A proposal is dropped when the owner has decided on its text before, whenever that was: an active or withdrawn item, a waiting, kept, changed or rejected card. Only a replaced item (and its card) and a lapsed card do not count, because the owner may go back to them. A change proposal whose replaced item was edited or withdrawn after the card was made is
/// refused (<see cref="MemoryOutcome.ReplacedItemChanged"/>) with nothing activated or withdrawn; its card then lapses (Expired, not Rejected, so the text may be proposed again). Deleting a withdrawn item for good also deletes the candidate it came from (it holds the owner's original sentence) in the same save. Candidates past their expiry are set Expired (under the owner lock) whenever candidates are listed, found, offered or the overview is read (<c>CountWaitingAsync</c> only counts: it leaves overdue ones out and writes and locks nothing);
/// offered. Every operation that reads, checks and then writes first drops what this long-lived context still tracks unchanged (so it reads the rows fresh) and runs inside the owner's lock (<see cref="MemoryOwnerLocks"/>), so two
/// clicks, two tabs or a pass and a click never overrun the cap, store a candidate twice or offer more than the limit. Only proposals of the conversation itself are offered, at most <see cref="MemoryLimits.OffersPerConversation"/> as cards, each once, earlier unshown ones first and then in the order the pass named them; how many proposals the conversation has decides its dose (<see cref="MemoryDose"/>, never lower than one stored on a candidate that still exists), and from the collecting card on no further proposal is a card. Unoffered facts about the owner are all offered, from whatever conversation.
/// </summary>
/// <param name="db">Ratio's database context</param>
/// <param name="clock">The time source</param>
/// <param name="locks">Serialises the writing operations of one owner</param>
public sealed class MemoryStore(RatioDbContext db, TimeProvider clock, MemoryOwnerLocks locks) : IMemoryStore
{
    public async Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken) =>
        await db.Set<MemoryItem>().AsNoTracking()
            .Where(item => item.OwnerId == ownerId && item.Status == MemoryItemStatus.Active)
            .OrderBy(item => item.CreatedUtc).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MemoryCandidate>> RecentRejectionsAsync(int ownerId, int limit, CancellationToken cancellationToken) =>
        await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Rejected)
            .OrderByDescending(candidate => candidate.DecidedUtc).ThenBy(candidate => candidate.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MemoryCandidate>> WaitingCandidatesAsync(int ownerId, CancellationToken cancellationToken)
    {
        await ExpireUnderLockAsync(ownerId, cancellationToken);
        return await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting)
            .OrderBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountWaitingAsync(int ownerId, CancellationToken cancellationToken)
    {
        var overdue = Overdue(Now());
        return db.Set<MemoryCandidate>()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting)
            .Where(Expression.Lambda<Func<MemoryCandidate, bool>>(Expression.Not(overdue.Body), overdue.Parameters))
            .CountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ConversationCandidateIdsAsync(int ownerId, Guid conversationId, CancellationToken cancellationToken) =>
        await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.ConversationId == conversationId)
            .Select(candidate => candidate.Id)
            .ToListAsync(cancellationToken);

    public async Task<MemoryCandidate?> FindWaitingCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken)
    {
        await ExpireUnderLockAsync(ownerId, cancellationToken);
        return await db.Set<MemoryCandidate>().AsNoTracking().SingleOrDefaultAsync(
            candidate => candidate.Id == candidateId && candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting,
            cancellationToken);
    }

    public Task<MemoryCandidate?> AddCandidateAsync(MemoryCandidate candidate, CancellationToken cancellationToken) =>
        locks.RunAsync(candidate.OwnerId, () => AddCandidateCoreAsync(candidate, cancellationToken), cancellationToken);

    private async Task<MemoryCandidate?> AddCandidateCoreAsync(MemoryCandidate candidate, CancellationToken cancellationToken)
    {
        if (candidate.Origin == MemoryCandidateOrigin.Proposed && (await IsKnownTextAsync(candidate.OwnerId, candidate.ProposedText, cancellationToken)
            || await IsRejectedSentenceAsync(candidate, cancellationToken)))
        {
            return null;
        }

        return await InsertCandidateAsync(candidate, cancellationToken);
    }

    private async Task<MemoryCandidate> InsertCandidateAsync(MemoryCandidate candidate, CancellationToken cancellationToken)
    {
        db.Add(candidate);
        await db.SaveChangesAsync(cancellationToken);
        return candidate;
    }

    private async Task<bool> IsRejectedSentenceAsync(MemoryCandidate proposal, CancellationToken cancellationToken)
    {
        var rejected = await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == proposal.OwnerId && candidate.Status == MemoryCandidateStatus.Rejected
                && candidate.Origin == MemoryCandidateOrigin.Proposed && candidate.IsOwnerFact == proposal.IsOwnerFact)
            .ToListAsync(cancellationToken);
        return rejected.Any(known => SameText(known.OriginQuote, proposal.OriginQuote)
            && (!proposal.IsOwnerFact
                || (known.AboutField == proposal.AboutField
                    && (proposal.AboutField is not null || SameText(known.ProposedText, proposal.ProposedText)))));
    }

    private async Task<bool> IsKnownTextAsync(int ownerId, string text, CancellationToken cancellationToken)
    {
        await ExpireAsync(ownerId, cancellationToken);
        var key = MemoryQuote.DuplicateKey(text);
        var items = db.Set<MemoryItem>().AsNoTracking().Where(item => item.OwnerId == ownerId);
        var texts = await items.Where(item => item.SupersededById == null)
            .Select(item => item.Text)
            .Concat(db.Set<MemoryCandidate>().AsNoTracking()
                .Where(candidate => candidate.OwnerId == ownerId && candidate.Status != MemoryCandidateStatus.Expired
                    && !items.Any(item => item.CandidateId == candidate.Id && item.SupersededById != null))
                .Select(candidate => candidate.ProposedText))
            .ToListAsync(cancellationToken);
        return texts.Any(known => string.Equals(MemoryQuote.DuplicateKey(known), key, StringComparison.Ordinal));
    }

    public Task<MemoryCandidate?> AskAgainAsync(MemoryCandidate candidate, CancellationToken cancellationToken) =>
        locks.RunAsync(candidate.OwnerId, () => AskAgainCoreAsync(candidate, cancellationToken), cancellationToken);

    private async Task<MemoryCandidate?> AskAgainCoreAsync(MemoryCandidate candidate, CancellationToken cancellationToken)
    {
        await ExpireAsync(candidate.OwnerId, cancellationToken);
        var activeTexts = await db.Set<MemoryItem>().AsNoTracking()
            .Where(item => item.OwnerId == candidate.OwnerId && item.Status == MemoryItemStatus.Active)
            .Select(item => item.Text)
            .ToListAsync(cancellationToken);
        if (activeTexts.Any(text => SameText(text, candidate.ProposedText)))
        {
            return null;
        }

        var waiting = await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(row => row.OwnerId == candidate.OwnerId && row.Status == MemoryCandidateStatus.Waiting)
            .OrderBy(row => row.CreatedUtc).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        return waiting.FirstOrDefault(row => SameText(row.ProposedText, candidate.ProposedText))
            ?? await InsertCandidateAsync(candidate, cancellationToken);
    }

    public Task<MemoryOffer> OfferAsync(
        int ownerId, Guid conversationId, IReadOnlyList<Guid> passProposalIds, IReadOnlyList<Guid> commandedIds, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => OfferCoreAsync(ownerId, conversationId, passProposalIds, commandedIds, cancellationToken), cancellationToken);

    private async Task<MemoryOffer> OfferCoreAsync(
        int ownerId, Guid conversationId, IReadOnlyList<Guid> passProposalIds, IReadOnlyList<Guid> commandedIds, CancellationToken cancellationToken)
    {
        await ExpireAsync(ownerId, cancellationToken);
        ForgetUnchanged<MemoryCandidate>();
        var proposals = db.Set<MemoryCandidate>().Where(candidate => candidate.OwnerId == ownerId
            && candidate.Origin == MemoryCandidateOrigin.Proposed);
        var own = await proposals.Where(candidate => !candidate.IsOwnerFact && candidate.ConversationId == conversationId)
            .ToListAsync(cancellationToken);
        var dose = DoseOf(own);
        var open = proposals.Where(candidate => candidate.Status == MemoryCandidateStatus.Waiting && candidate.OfferedInConversation == null);
        var free = dose == MemoryDose.Many
            ? 0
            : MemoryLimits.OffersPerConversation - own.Count(candidate => candidate.OfferedInConversation == conversationId)
                - await DraftStepCounts.AskedAsync(db, ownerId, conversationId, cancellationToken);
        var order = passProposalIds.ToList();
        var offered = await db.Set<MemoryCandidate>()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting && commandedIds.Contains(candidate.Id))
            .OrderBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .ToListAsync(cancellationToken);
        free -= offered.Count(candidate => own.Contains(candidate) && candidate.OfferedInConversation != conversationId);
        offered.AddRange(own.Where(candidate => candidate.Status == MemoryCandidateStatus.Waiting && candidate.OfferedInConversation == null && !offered.Contains(candidate))
            .OrderBy(candidate => order.IndexOf(candidate.Id)).ThenBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .Take(Math.Max(0, free))
            .ToList());
        var handedOutNow = own.Where(candidate => candidate.Dose is null
                && (order.Contains(candidate.Id) || (candidate.Status == MemoryCandidateStatus.Waiting && candidate.OfferedInConversation == null)))
            .ToList();
        foreach (var candidate in handedOutNow)
        {
            candidate.Dose = dose;
        }

        var leftWithoutCard = handedOutNow.Any(candidate => candidate.Status == MemoryCandidateStatus.Waiting && !offered.Contains(candidate));

        var facts = await open.Where(candidate => candidate.IsOwnerFact)
            .OrderBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .ToListAsync(cancellationToken);
        offered.AddRange(facts.Except(offered).ToList());
        foreach (var candidate in offered)
        {
            candidate.OfferedInConversation ??= conversationId;
        }

        await db.SaveChangesAsync(cancellationToken);
        // A question after a changed draft may have taken a place, so also one of few proposals can be left; it then gets the line.
        return new MemoryOffer(offered, leftWithoutCard ? (dose == MemoryDose.Few ? MemoryDose.Normal : dose) : null);
    }

    private static MemoryDose DoseOf(IReadOnlyList<MemoryCandidate> own)
    {
        var counted = own.Count switch
        {
            <= MemoryLimits.DoseFewMax => MemoryDose.Few,
            <= MemoryLimits.DoseNormalMax => MemoryDose.Normal,
            _ => MemoryDose.Many,
        };
        var reached = own.Max(candidate => candidate.Dose);
        return reached > counted ? reached.Value : counted;
    }

    public Task<MemoryActivationResult> ActivateItemAsync(MemoryActivation activation, CancellationToken cancellationToken) =>
        locks.RunAsync(activation.OwnerId, () => ActivateItemCoreAsync(activation, cancellationToken), cancellationToken);

    private async Task<MemoryActivationResult> ActivateItemCoreAsync(MemoryActivation activation, CancellationToken cancellationToken)
    {
        var text = activation.Text.Trim();
        var quote = activation.OriginQuote.Trim();
        if (!IsValidText(text) || quote.Length > MemoryLimits.QuoteMaxChars)
        {
            return new MemoryActivationResult(MemoryOutcome.TextInvalid, null);
        }

        var keywords = ValidKeywords(activation.Kind, activation.Keywords, []);
        if (keywords is null)
        {
            return new MemoryActivationResult(MemoryOutcome.KeywordsInvalid, null);
        }

        MemoryCandidate? candidate = null;
        if (activation.CandidateId is { } candidateId)
        {
            await ExpireAsync(activation.OwnerId, cancellationToken);
            ForgetUnchanged<MemoryCandidate>();
            candidate = await db.Set<MemoryCandidate>().SingleOrDefaultAsync(
                row => row.Id == candidateId && row.OwnerId == activation.OwnerId && row.Status == MemoryCandidateStatus.Waiting,
                cancellationToken);
            if (candidate is null)
            {
                return new MemoryActivationResult(MemoryOutcome.NotFound, null);
            }
        }

        var active = await ActiveTrackedAsync(activation.OwnerId, cancellationToken);
        var replaced = active.FirstOrDefault(item => item.Id == activation.ReplacesItemId);
        if (activation.ReplacesItemId is not null && (replaced is null || (candidate is not null && replaced.ChangedUtc > candidate.CreatedUtc)))
        {
            if (candidate is not null)
            {
                candidate.Status = MemoryCandidateStatus.Expired;
                candidate.DecidedUtc = Now();
                await db.SaveChangesAsync(cancellationToken);
            }

            return new MemoryActivationResult(MemoryOutcome.ReplacedItemChanged, null);
        }

        var remaining = active.Where(item => item != replaced).ToList();
        if (remaining.Any(item => SameText(item.Text, text)))
        {
            return new MemoryActivationResult(MemoryOutcome.Duplicate, null);
        }

        var fact = candidate?.IsOwnerFact == true && activation.Kind == MemoryKind.Preference;
        if (fact ? !FitsFacts(remaining, MemoryPromptBlock.Entry(text, MemoryOrigins.IsPasted(activation.Origin))) : !FitsGroup(remaining, activation.Kind, MemoryPromptBlock.Entry(text, MemoryOrigins.IsPasted(activation.Origin))))
        {
            return new MemoryActivationResult(MemoryOutcome.CapReached, null);
        }

        var now = Now();
        var stored = new MemoryItem
        {
            Id = Guid.NewGuid(),
            OwnerId = activation.OwnerId,
            Kind = activation.Kind,
            Text = text,
            OriginQuote = quote,
            Origin = activation.Origin,
            Status = MemoryItemStatus.Active,
            CreatedUtc = candidate is not null && string.Equals(candidate.OriginQuote.Trim(), quote, StringComparison.Ordinal) ? candidate.CreatedUtc : now,
            ChangedUtc = now,
            ReviewUtc = now.AddDays(MemoryLimits.ReviewAfterDays),
            CandidateId = candidate?.Id,
            Keywords = keywords.ToList(),
            IsOwnerFact = fact,
            AboutField = fact ? candidate!.AboutField : null,
        };
        db.Add(stored);
        if (candidate is not null)
        {
            candidate.Status = activation.CandidateDecision ?? MemoryCandidateStatus.Accepted;
            candidate.DecidedUtc = now;
        }

        if (replaced is not null)
        {
            replaced.Status = MemoryItemStatus.Withdrawn;
            replaced.ChangedUtc = now;
            replaced.SupersededById = stored.Id;
        }

        await using var transaction = activation.GuessId is null && activation.HabitId is null ? null : await db.Database.BeginTransactionAsync(cancellationToken);
        if (activation.GuessId is { } guessId && !await GuessActivation.TakeAsync(db, activation.OwnerId, guessId, cancellationToken)
            || activation.HabitId is { } habitId && !await HabitActivation.TakeAsync(db, activation.OwnerId, habitId, cancellationToken))
        {
            db.ChangeTracker.Clear();
            return new MemoryActivationResult(MemoryOutcome.NotFound, null);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new MemoryActivationResult(MemoryOutcome.Done, stored);
    }

    public Task<MemoryOutcome> RejectCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => RejectCandidateCoreAsync(ownerId, candidateId, cancellationToken), cancellationToken);

    private async Task<MemoryOutcome> RejectCandidateCoreAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken)
    {
        await ExpireAsync(ownerId, cancellationToken);
        var candidate = await db.Set<MemoryCandidate>().SingleOrDefaultAsync(
            row => row.Id == candidateId && row.OwnerId == ownerId && row.Status == MemoryCandidateStatus.Waiting, cancellationToken);
        if (candidate is null)
        {
            return MemoryOutcome.NotFound;
        }

        candidate.Status = MemoryCandidateStatus.Rejected;
        candidate.DecidedUtc = Now();
        await db.SaveChangesAsync(cancellationToken);
        return MemoryOutcome.Done;
    }

    public Task<MemoryOutcome> ChangeItemAsync(
        int ownerId, Guid itemId, string text, MessageSegmentKind textKind, MemoryKind? kind, IReadOnlyList<string>? keywords,
        CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => ChangeItemCoreAsync(ownerId, itemId, text, textKind, kind, keywords, cancellationToken), cancellationToken);

    private async Task<MemoryOutcome> ChangeItemCoreAsync(
        int ownerId, Guid itemId, string text, MessageSegmentKind textKind, MemoryKind? kind, IReadOnlyList<string>? keywords,
        CancellationToken cancellationToken)
    {
        var active = await ActiveTrackedAsync(ownerId, cancellationToken);
        var item = active.FirstOrDefault(row => row.Id == itemId);
        if (item is null)
        {
            return MemoryOutcome.NotFound;
        }

        var trimmed = text.Trim();
        if (!IsValidText(trimmed))
        {
            return MemoryOutcome.TextInvalid;
        }

        var newKind = kind ?? item.Kind;
        var newKeywords = ValidKeywords(newKind, keywords, MemoryKinds.IsAnchored(item.Kind) ? item.Keywords : []);
        if (newKeywords is null)
        {
            return MemoryOutcome.KeywordsInvalid;
        }

        var origin = textKind != MessageSegmentKind.Speech && !string.Equals(item.Text, trimmed, StringComparison.Ordinal)
            ? MemoryItemOrigin.PastedByCommand
            : item.Origin;
        var others = active.Where(row => row != item).ToList();
        if (others.Any(row => SameText(row.Text, trimmed)))
        {
            return MemoryOutcome.Duplicate;
        }

        var staysInGroup = MemoryKinds.IsAnchored(newKind) == MemoryKinds.IsAnchored(item.Kind);
        var stillFact = item.IsOwnerFact && newKind == MemoryKind.Preference;
        if (stillFact ? !FitsFacts(others, MemoryPromptBlock.Entry(trimmed, MemoryOrigins.IsPasted(origin))) : !FitsGroup(others, newKind, MemoryPromptBlock.Entry(trimmed, MemoryOrigins.IsPasted(origin)), staysInGroup))
        {
            return MemoryOutcome.CapReached;
        }

        item.Origin = origin;
        item.Text = trimmed;
        item.Kind = newKind;
        item.IsOwnerFact = stillFact;
        item.AboutField = stillFact ? item.AboutField : null;
        item.Keywords = newKeywords.ToList();
        item.ChangedUtc = Now();
        await db.SaveChangesAsync(cancellationToken);
        return MemoryOutcome.Done;
    }

    public Task<MemoryOutcome> WithdrawItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => WithdrawItemCoreAsync(ownerId, itemId, cancellationToken), cancellationToken);

    private async Task<MemoryOutcome> WithdrawItemCoreAsync(int ownerId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = (await ActiveTrackedAsync(ownerId, cancellationToken)).FirstOrDefault(row => row.Id == itemId);
        if (item is null)
        {
            return MemoryOutcome.NotFound;
        }

        item.Status = MemoryItemStatus.Withdrawn;
        item.ChangedUtc = Now();
        await db.SaveChangesAsync(cancellationToken);
        return MemoryOutcome.Done;
    }

    public Task<MemoryOutcome> DeleteItemAsync(int ownerId, Guid itemId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => DeleteItemCoreAsync(ownerId, itemId, cancellationToken), cancellationToken);

    private async Task<MemoryOutcome> DeleteItemCoreAsync(int ownerId, Guid itemId, CancellationToken cancellationToken)
    {
        var item = await db.Set<MemoryItem>().SingleOrDefaultAsync(row => row.Id == itemId && row.OwnerId == ownerId, cancellationToken);
        if (item is null)
        {
            return MemoryOutcome.NotFound;
        }

        if (item.Status != MemoryItemStatus.Withdrawn)
        {
            return MemoryOutcome.NotAllowed;
        }

        db.Remove(item);
        if (item.CandidateId is { } candidateId)
        {
            var origin = await db.Set<MemoryCandidate>().SingleOrDefaultAsync(
                row => row.Id == candidateId && row.OwnerId == ownerId, cancellationToken);
            if (origin is not null)
            {
                db.Remove(origin);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return MemoryOutcome.Done;
    }

    public Task<MemoryOutcome> DeleteCandidateAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, () => DeleteCandidateCoreAsync(ownerId, candidateId, cancellationToken), cancellationToken);

    private async Task<MemoryOutcome> DeleteCandidateCoreAsync(int ownerId, Guid candidateId, CancellationToken cancellationToken)
    {
        await ExpireAsync(ownerId, cancellationToken);
        var candidate = await db.Set<MemoryCandidate>().SingleOrDefaultAsync(
            row => row.Id == candidateId && row.OwnerId == ownerId, cancellationToken);
        if (candidate is null)
        {
            return MemoryOutcome.NotFound;
        }

        if (candidate.Status is not (MemoryCandidateStatus.Rejected or MemoryCandidateStatus.Expired))
        {
            return MemoryOutcome.NotAllowed;
        }

        db.Remove(candidate);
        await db.SaveChangesAsync(cancellationToken);
        return MemoryOutcome.Done;
    }

    public async Task<MemoryOverview> OverviewAsync(int ownerId, CancellationToken cancellationToken)
    {
        await ExpireUnderLockAsync(ownerId, cancellationToken);
        var items = await db.Set<MemoryItem>().AsNoTracking()
            .Where(item => item.OwnerId == ownerId)
            .OrderBy(item => item.CreatedUtc).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var candidates = await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == ownerId
                && (candidate.Status == MemoryCandidateStatus.Waiting || candidate.Status == MemoryCandidateStatus.Rejected))
            .OrderBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .ToListAsync(cancellationToken);
        var expired = await db.Set<MemoryCandidate>().AsNoTracking()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Expired)
            .OrderBy(candidate => candidate.CreatedUtc).ThenBy(candidate => candidate.Id)
            .ToListAsync(cancellationToken);
        var proposals = db.Set<MemoryCandidate>()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Origin == MemoryCandidateOrigin.Proposed
                && !db.Set<MemoryItem>().Any(item => item.CandidateId == candidate.Id && item.Origin == MemoryItemOrigin.OwnerCommand));
        var grouped = (await proposals.GroupBy(candidate => new { candidate.Kind, candidate.Status })
            .Select(group => new { group.Key.Kind, group.Key.Status, Count = group.Count() })
            .ToListAsync(cancellationToken))
            .ToLookup(row => row.Kind);
        var dosed = (await proposals.Where(candidate => candidate.Dose != null).GroupBy(candidate => new { candidate.Dose, candidate.Status })
            .Select(group => new { group.Key.Dose, group.Key.Status, Count = group.Count() })
            .ToListAsync(cancellationToken))
            .ToLookup(row => row.Dose!.Value);
        var byKind = Enum.GetValues<MemoryKind>().Select(kind => KindCounts(kind, grouped[kind].ToDictionary(row => row.Status, row => row.Count))).ToList();
        var counts = new MemoryCounts(byKind.Sum(row => row.Proposed), byKind.Sum(row => row.Kept), byKind.Sum(row => row.Rejected), byKind.Sum(row => row.Expired));
        var activeTexts = items.Where(item => item.Status == MemoryItemStatus.Active).ToDictionary(item => item.Id, item => item.Text);
        var texts = items.ToDictionary(item => item.Id, item => item.Text);
        var activeQuotes = items.Where(item => item.Status == MemoryItemStatus.Active).ToDictionary(item => item.Id, item => item.OriginQuote);
        var itemViews = items.Select(item => MemoryItemView.Of(item, item.SupersededById is { } successor ? texts.GetValueOrDefault(successor) : null)).ToList();
        return new MemoryOverview(itemViews, candidates.Select(candidate => MemoryCandidateView.Of(candidate, activeTexts, activeQuotes) with
            {
                ConversationId = candidate.Status == MemoryCandidateStatus.Waiting ? candidate.ConversationId : null,
            }).ToList(), counts,
            expired.Select(candidate => MemoryCandidateView.Of(candidate, activeTexts, activeQuotes)).ToList(), byKind,
            Enum.GetValues<MemoryDose>().Select(dose => DoseCounts(dose, dosed[dose].ToDictionary(row => row.Status, row => row.Count))).ToList());
    }

    public async Task<MemoryCurrent> CurrentAsync(
        int ownerId, IReadOnlyCollection<Guid> candidateIds, IReadOnlyCollection<Guid> itemIds, Guid? doseConversationId, CancellationToken cancellationToken)
    {
        var now = Now();
        var waiting = candidateIds.Count == 0
            ? []
            : await db.Set<MemoryCandidate>().AsNoTracking()
                .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting && candidate.ExpiresUtc > now && candidateIds.Contains(candidate.Id))
                .Select(candidate => candidate.Id)
                .ToListAsync(cancellationToken);
        var active = itemIds.Count == 0
            ? []
            : await db.Set<MemoryItem>().AsNoTracking()
                .Where(item => item.OwnerId == ownerId && item.Status == MemoryItemStatus.Active && itemIds.Contains(item.Id))
                .ToListAsync(cancellationToken);
        if (doseConversationId is not { } conversationId)
        {
            return new MemoryCurrent(waiting, active);
        }

        var inConversation = db.Set<MemoryCandidate>().Where(candidate => candidate.OwnerId == ownerId && candidate.ConversationId == conversationId
            && candidate.Status == MemoryCandidateStatus.Waiting && candidate.ExpiresUtc > now);
        var unshown = await inConversation.CountAsync(
            candidate => candidate.Origin == MemoryCandidateOrigin.Proposed && !candidate.IsOwnerFact && candidate.OfferedInConversation == null,
            cancellationToken);
        return new MemoryCurrent(waiting, active, unshown, await inConversation.CountAsync(cancellationToken));
    }

    private async Task<List<MemoryItem>> ActiveTrackedAsync(int ownerId, CancellationToken cancellationToken)
    {
        ForgetUnchanged<MemoryItem>();
        return await db.Set<MemoryItem>()
            .Where(item => item.OwnerId == ownerId && item.Status == MemoryItemStatus.Active)
            .OrderBy(item => item.CreatedUtc).ThenBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    private void ForgetUnchanged<TEntity>() where TEntity : class
    {
        foreach (var entry in db.ChangeTracker.Entries<TEntity>().Where(entry => entry.State == EntityState.Unchanged).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private Task<bool> ExpireUnderLockAsync(int ownerId, CancellationToken cancellationToken) =>
        locks.RunAsync(ownerId, async () =>
        {
            await ExpireAsync(ownerId, cancellationToken);
            return true;
        }, cancellationToken);

    private async Task ExpireAsync(int ownerId, CancellationToken cancellationToken)
    {
        var now = Now();
        await db.Set<MemoryCandidate>()
            .Where(candidate => candidate.OwnerId == ownerId && candidate.Status == MemoryCandidateStatus.Waiting)
            .Where(Overdue(now))
            .ExecuteUpdateAsync(
                set => set.SetProperty(candidate => candidate.Status, MemoryCandidateStatus.Expired)
                    .SetProperty(candidate => candidate.DecidedUtc, (DateTime?)now),
                cancellationToken);
    }

    private static Expression<Func<MemoryCandidate, bool>> Overdue(DateTime now) => candidate => candidate.ExpiresUtc < now;

    private static MemoryKindCounts KindCounts(MemoryKind kind, IReadOnlyDictionary<MemoryCandidateStatus, int> byStatus)
    {
        int Of(MemoryCandidateStatus status) => byStatus.GetValueOrDefault(status);
        return new MemoryKindCounts(
            kind, byStatus.Values.Sum(), Of(MemoryCandidateStatus.Accepted) + Of(MemoryCandidateStatus.Changed), Of(MemoryCandidateStatus.Rejected),
            Of(MemoryCandidateStatus.Expired));
    }

    private static MemoryDoseCounts DoseCounts(MemoryDose dose, IReadOnlyDictionary<MemoryCandidateStatus, int> byStatus)
    {
        var (min, max) = dose switch
        {
            MemoryDose.Few => (1, (int?)MemoryLimits.DoseFewMax),
            MemoryDose.Normal => (MemoryLimits.DoseFewMax + 1, MemoryLimits.DoseNormalMax),
            _ => (MemoryLimits.DoseNormalMax + 1, null),
        };
        return new MemoryDoseCounts(
            dose, min, max, byStatus.Values.Sum(),
            byStatus.GetValueOrDefault(MemoryCandidateStatus.Accepted) + byStatus.GetValueOrDefault(MemoryCandidateStatus.Changed));
    }

    private static IReadOnlyList<string>? ValidKeywords(MemoryKind kind, IReadOnlyList<string>? given, IReadOnlyList<string> stored)
    {
        if (!MemoryKinds.IsAnchored(kind))
        {
            return given is { Count: > 0 } ? null : [];
        }

        var cleaned = MemoryKeywords.Clean(given ?? stored);
        return cleaned.Count > 0 ? cleaned : null;
    }

    private static bool FitsGroup(IReadOnlyList<MemoryItem> others, MemoryKind kind, string entry, bool staysInGroup = false)
    {
        if (!MemoryKinds.IsAnchored(kind))
        {
            return MemoryPromptBlock.Fits(others.Where(item => !MemoryKinds.IsAnchored(item.Kind) && !item.IsOwnerFact).Select(MemoryPromptBlock.Entry).Append(entry));
        }

        return staysInGroup || others.Count(item => MemoryKinds.IsAnchored(item.Kind)) < MemoryLimits.AnchoredMaxActive;
    }

    private static bool FitsFacts(IReadOnlyList<MemoryItem> others, string entry)
    {
        var facts = others.Where(item => item.IsOwnerFact).ToList();
        return facts.Count < MemoryLimits.OwnerFactsMaxItems
            && facts.Sum(item => MemoryPromptBlock.Entry(item).Length) + entry.Length + MemoryLimits.OwnerFactsLineOverhead * (facts.Count + 1) <= MemoryLimits.OwnerFactsBlockMaxChars;
    }

    private static bool IsValidText(string text) => text.Length > 0 && text.Length <= MemoryLimits.ItemMaxChars;

    private static bool SameText(string stored, string text) => string.Equals(MemoryQuote.DuplicateKey(stored), MemoryQuote.DuplicateKey(text), StringComparison.Ordinal);

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
