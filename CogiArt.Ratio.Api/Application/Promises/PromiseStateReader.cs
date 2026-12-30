// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// Puts together the state of the reading for promises (scoped); it writes nothing. A line that is not kept shows only while its
/// conversation is readable, with the owner's words read live from it.
/// </summary>
/// <param name="store">The tables of the promises</param>
/// <param name="runs">The runs in memory</param>
/// <param name="model">The model of the memory pass</param>
/// <param name="clock">Its local zone is the one the hours are reckoned in</param>
public sealed class PromiseStateReader(IPromiseStore store, OrchestrationRunStore runs, ReadingModel model, TimeProvider clock)
{
    public async Task<PromiseStateView> ReadAsync(int ownerId, CancellationToken cancellationToken)
    {
        var switched = await store.SwitchAsync(ownerId, cancellationToken);
        var lines = await store.PromisesAsync(ownerId, cancellationToken);
        var llm = await model.ResolveAsync(cancellationToken);
        var enabled = switched?.SinceUtc is not null;
        var count = PromiseCount.Of(lines, switched?.CounterSinceUtc);
        var offersEnabled = switched?.OfferSinceUtc is not null;
        var offerCount = PromiseOfferCount.Of(lines, switched?.OfferCounterSinceUtc);
        return new PromiseStateView(
            enabled,
            switched?.SinceUtc,
            llm is null ? null : new ReadingReceiverView(llm.ProviderName ?? llm.Provider.ProviderName, llm.ApiModelId),
            PromiseLimits.MeasuredModel,
            clock.LocalTimeZone.Id,
            switched?.LastRoundUtc,
            switched?.LastNotKept ?? 0,
            switched?.LastUnanswered ?? 0,
            LeftOfToday(switched),
            enabled && count.Wrong >= PromiseLimits.HintFromWrong ? count : null,
            switched?.StoppedByCounterUtc is not null,
            Views(ownerId, lines),
            offersEnabled,
            offersEnabled && offerCount.Wrong >= PromiseLimits.OfferSlowFromNo ? offerCount : null,
            switched?.OfferStoppedByCounterUtc is not null);
    }

    /// <summary>What the last round left, as long as that round is of the present local day.</summary>
    private int LeftOfToday(PromiseSwitch? switched) =>
        switched?.LastRoundUtc is { } round && LocalDay(round) == LocalDay(clock.GetUtcNow().UtcDateTime) ? switched.LastLeft : 0;

    private DateTime LocalDay(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone).Date;

    private List<PromiseView> Views(int ownerId, IReadOnlyList<Promise> lines)
    {
        var conversations = runs.AllConversations(ownerId);
        var readable = conversations.SelectMany(conversation => conversation).ToDictionary(run => run.Id, run => run.ConversationId);
        var messages = ReadingMessages.Usable(conversations, DateTime.MinValue).ToDictionary(message => message.RunId, message => message.Text);
        return lines
            .Where(line => line.Matter is not null && (line.RunId is not { } runId || readable.ContainsKey(runId)))
            .OrderBy(line => line.SaidUtc).ThenBy(line => line.FoundUtc).ThenBy(line => line.Id)
            .Select(line => new PromiseView(
                line.Id, line.Matter!, line.DueOn, line.SaidUtc, Quote(line, messages), line.RunId,
                line.RunId is { } runId ? readable[runId] : null, line.KeptUtc is not null, line.End))
            .ToList();
    }

    private static string? Quote(Promise line, IReadOnlyDictionary<Guid, string> messages) =>
        line is { RunId: { } runId, QuoteStart: { } start, QuoteLength: { } length }
        && messages.TryGetValue(runId, out var text) && start + length <= text.Length
            ? text.Substring(start, length)
            : null;
}
