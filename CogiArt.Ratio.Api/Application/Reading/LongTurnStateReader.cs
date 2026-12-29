// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>Puts together the state of the weekly reading (scoped); it writes nothing.</summary>
/// <param name="store">The tables of the reading</param>
/// <param name="guesses">The shown guesses</param>
/// <param name="model">The model of the memory pass</param>
/// <param name="clock">Its local zone is the one the service reckons in</param>
public sealed class LongTurnStateReader(IReadingStore store, GuessReader guesses, ReadingModel model, TimeProvider clock)
{
    public async Task<LongTurnStateView> ReadAsync(int ownerId, CancellationToken cancellationToken)
    {
        var switched = await store.LongTurnSwitchAsync(ownerId, cancellationToken);
        var last = await store.LastReadingAsync(ownerId, cancellationToken);
        var all = await guesses.StoredAsync(ownerId, cancellationToken);
        var shown = await guesses.ShownAsync(ownerId, cancellationToken);
        var llm = await model.ResolveAsync(cancellationToken);
        return new LongTurnStateView(
            switched?.LongTurnsSinceUtc is not null,
            switched?.LongTurnsSinceUtc,
            last is null ? null : new LastReadingView(last.StartedUtc, last.Outcome, last.Messages, last.LeftOutByLimit, last.Named, last.Stored),
            llm is null ? null : new ReadingReceiverView(llm.ProviderName ?? llm.Provider.ProviderName, llm.ApiModelId),
            new GuessCountsView(
                shown.Count,
                all.Count(guess => guess.State == GuessState.Waiting && guess.ShownUtc is null),
                all.Count(guess => guess.State == GuessState.Declined)),
            clock.LocalTimeZone.Id);
    }
}
