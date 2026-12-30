// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// The offers of help (scoped): today's offer, noted as made when it is first handed out, and whether a line is still open for a run
/// that asks for help with it. No offer while a confirmation waits for the owner.
/// </summary>
/// <param name="store">The tables of the promises</param>
/// <param name="state">The lines as the page shows them</param>
/// <param name="runs">The runs in memory</param>
/// <param name="clock">The time source; its local zone decides the day</param>
public sealed class PromiseOffers(IPromiseStore store, PromiseStateReader state, OrchestrationRunStore runs, TimeProvider clock)
{
    public async Task<PromiseOfferView?> TodayAsync(int ownerId, CancellationToken cancellationToken)
    {
        var switched = await store.SwitchAsync(ownerId, cancellationToken);
        if (switched?.OfferSinceUtc is null || runs.WaitingRunId(ownerId) is not null)
        {
            return null;
        }

        var shown = (await state.ReadAsync(ownerId, cancellationToken)).Lines.Where(line => line.End is null).ToList();
        var stored = (await store.PromisesAsync(ownerId, cancellationToken)).ToDictionary(line => line.Id);
        var candidates = shown.Where(line => stored.ContainsKey(line.Id))
            .Select(line => new PromiseOfferCandidate(
                line.Id, line.DueOn, line.SaidUtc, stored[line.Id].OfferedUtc is not null, stored[line.Id].OfferAnswer is not null))
            .ToList();
        var chosen = PromiseOfferChoice.Choose(
            clock.GetUtcNow().UtcDateTime, clock.LocalTimeZone, candidates, switched.LastOfferUtc, switched.LastOfferPromiseId,
            PromiseOfferCount.Of(stored.Values, switched.OfferCounterSinceUtc).Wrong);
        if (chosen is not { } id || (id != switched.LastOfferPromiseId && !await store.NoteOfferAsync(ownerId, id, cancellationToken)))
        {
            return null;
        }

        var view = shown.Single(line => line.Id == id);
        return new PromiseOfferView(view.Id, view.Matter, view.DueOn, view.SaidUtc, view.Quote);
    }

    /// <summary>Whether the line is one of the present owner and still open.</summary>
    public async Task<bool> IsOpenAsync(int ownerId, Guid promiseId, CancellationToken cancellationToken) =>
        (await store.PromisesAsync(ownerId, cancellationToken)).Any(line => line.Id == promiseId && line.End is null);
}
