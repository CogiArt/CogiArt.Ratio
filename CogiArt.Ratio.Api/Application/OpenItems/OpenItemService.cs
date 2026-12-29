// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// The list "Still open" for the owner's page: asks the apps (<see cref="OpenItemReadCache"/> at most once in two minutes), notes what they said
/// and joins the followed lines with the texts just read. No model is involved, and the list reaches no prompt (<c>OpenItemIsolationGuardTests</c>).
/// </summary>
/// <param name="owner">The current owner</param>
/// <param name="reader">Asks the apps</param>
/// <param name="cache">The last read</param>
/// <param name="store">The followed lines</param>
/// <param name="clock">The time source</param>
public sealed class OpenItemService(ICurrentOwnerId owner, IOpenItemReader reader, OpenItemReadCache cache, IOpenItemStore store, TimeProvider clock)
{
    /// <param name="cancellationToken">The request's cancellation</param>
    public async Task<OpenItemsView> ReadAsync(CancellationToken cancellationToken) =>
        await ViewAsync(await cache.GetAsync(owner.Value, AskAsync, cancellationToken), cancellationToken);

    /// <summary>The list after a click: from the last read, so the owner does not wait for the apps.</summary>
    /// <param name="cancellationToken">The request's cancellation</param>
    public async Task<OpenItemsView> ReadAgainAsync(CancellationToken cancellationToken) =>
        cache.Last(owner.Value) is { } last ? await ViewAsync(last, cancellationToken) : await ReadAsync(cancellationToken);

    /// <param name="itemId">The line</param>
    /// <param name="decision">The owner's click</param>
    /// <param name="cancellationToken">The request's cancellation</param>
    public Task<OpenItemOutcome> DecideAsync(Guid itemId, OpenItemDecision decision, CancellationToken cancellationToken) =>
        store.DecideAsync(owner.Value, itemId, decision, cancellationToken);

    private async Task<OpenItemsView> ViewAsync(IReadOnlyList<SourceRead> reads, CancellationToken cancellationToken)
    {
        var shown = ShownSince();
        var connected = reads.Where(read => read.State != OpenItemReadState.NotConnected).ToDictionary(read => read.Source);
        var items = (await store.ListAsync(owner.Value, cancellationToken))
            .Where(item => connected.ContainsKey(item.Source) && (item.End is null || item.EndedUtc >= shown))
            .ToList();
        var entries = reads.ToDictionary(read => read.Source, read => read.Entries.ToDictionary(entry => entry.ExternalId));
        var ended = items.Where(item => item.End is not null).ToList();
        var byOwner = ended.Count(item => item.End == OpenItemEnd.DoneByOwner);
        return new OpenItemsView(
            [.. items.Where(item => item.End is null).OrderBy(item => item.DueOn ?? DateOnly.MaxValue).ThenByDescending(item => item.CreatedUtc).Select(View)],
            [.. ended.OrderByDescending(item => item.EndedUtc).Select(View)],
            [.. reads.Select(read => new OpenItemSourceView(read.Source, read.State, read.ReadUtc, read.HasMore))],
            reads.FirstOrDefault(read => read.Source == OpenItemSource.Auditus)?.Names,
            byOwner + ended.Count(item => item.End == OpenItemEnd.ReadDone),
            byOwner,
            OpenItemLimits.EndedShownDays);

        OpenItemView View(OpenItem item)
        {
            var entry = entries[item.Source].GetValueOrDefault(item.ExternalId);
            return new OpenItemView(
                item.Id, item.Source, entry?.Kind, entry?.Title, entry?.Detail, item.CreatedUtc, item.DueOn, entry?.Link, item.End, item.EndedUtc);
        }
    }

    /// <summary>
    /// Runs to its own time limit even when the page is left, so leaving and coming back cannot start read after read. The followed notes
    /// come in random order, so notes Auditus no longer has cannot take the single reads from the others for good. A followed line that was not read this
    /// time keeps the text of the last read, for the page only: the store has already noted what was really read.
    /// </summary>
    private async Task<IReadOnlyList<SourceRead>> AskAsync()
    {
        var shown = ShownSince();
        var followed = (await store.ListAsync(owner.Value, CancellationToken.None)).Where(item => item.End is null || item.EndedUtc >= shown).ToList();
        var notes = followed.Where(item => item.Source == OpenItemSource.Auditus)
            .OrderBy(item => item.End is not null)
            .ThenBy(_ => Random.Shared.Next())
            .Select(item => item.ExternalId)
            .ToList();
        var reads = await reader.ReadAsync(notes, CancellationToken.None);
        await store.NoteAsync(owner.Value, reads, CancellationToken.None);
        var earlier = cache.Last(owner.Value) ?? [];
        return [.. reads.Select(read => read.WithTextsOf(
            earlier.FirstOrDefault(before => before.Source == read.Source),
            followed.Where(item => item.Source == read.Source).Select(item => item.ExternalId).ToHashSet()))];
    }

    private DateTime ShownSince() => clock.GetUtcNow().UtcDateTime.AddDays(-OpenItemLimits.EndedShownDays);
}
