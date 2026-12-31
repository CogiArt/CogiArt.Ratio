// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// The daily round of one owner (singleton, a scope of its own for every database step): the owner's new usable messages, oldest
/// first, one finder call each, then the guard for the named lines up to the cap per message, then one storing step per message. A try
/// is written before its finder call. Directly before every call the switch, its beginning and the model are read anew; a change cancels
/// the round. <see cref="Cancel"/> ends a round at work.
/// </summary>
/// <param name="scopes">Creates the scope of each database step</param>
/// <param name="runs">The runs in memory</param>
/// <param name="model">The model calls</param>
/// <param name="clock">The time source and the zone the hours are reckoned in</param>
/// <param name="logger">Counts only</param>
public sealed class PromiseRunner(
    IServiceScopeFactory scopes, OrchestrationRunStore runs, ReadingModel model, TimeProvider clock, ILogger<PromiseRunner> logger)
{
    private readonly ReadingGate _gate = new(model, logger);

    /// <summary>Ends the owner's round at work, if any: nothing more is sent and nothing more is stored.</summary>
    /// <param name="ownerId">The owner</param>
    public void Cancel(int ownerId) => _gate.Cancel(ownerId);

    /// <summary>Runs a round for the owner when one is due.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="stopping">Cancelled when the app stops</param>
    public Task<ReadingAttempt> RunAsync(int ownerId, CancellationToken stopping) =>
        _gate.RunAsync(ownerId, token => RoundAsync(ownerId, token), stopping);

    private async Task<ReadingAttempt> RoundAsync(int ownerId, CancellationToken cancellationToken)
    {
        var (switched, marks) = await WithStoreAsync(async store => (
            await store.SwitchAsync(ownerId, cancellationToken), await store.MessagesAsync(ownerId, cancellationToken)));
        if (switched?.SinceUtc is not { } since)
        {
            return ReadingAttempt.SwitchedOff;
        }

        var today = Local(Now()).Date;
        var closed = marks
            .Where(mark => mark.Read || mark.Tries >= PromiseLimits.MaxTries || Local(mark.LastTriedUtc).Date >= today)
            .Select(mark => mark.RunId)
            .ToHashSet();
        var conversations = runs.AllConversations(ownerId);
        var waiting = ReadingMessages.Usable(conversations, since).Reverse().Where(message => !closed.Contains(message.RunId)).ToList();
        if (!PromiseDue.MayStart(Now(), clock.LocalTimeZone, switched.LastRoundUtc, waiting.Count > 0))
        {
            return waiting.Count == 0 ? ReadingAttempt.NothingToRead : ReadingAttempt.NotDue;
        }

        if (conversations.Any(conversation => conversation.Any(run => run.IsUnfinished)))
        {
            return ReadingAttempt.Busy;
        }

        if (await model.ResolveAsync(cancellationToken) is not { } llm)
        {
            return ReadingAttempt.NoModel;
        }

        var round = waiting.Take(PromiseLimits.MessagesPerRound).ToList();
        var sent = 0;
        var silent = 0;
        for (var index = 0; index < round.Count; index++)
        {
            var local = Local(Now());
            if (local.Date != today || local.Hour >= PromiseLimits.DueBeforeHour || silent >= PromiseLimits.SilentCallsToEndRound)
            {
                break;
            }

            var message = round[index];
            var receiver = await GateAsync(ownerId, since, llm, cancellationToken);
            if (!await WithStoreAsync(store => store.BeginTryAsync(
                    ownerId, since, message.RunId, sent == 0, waiting.Count - index, cancellationToken)))
            {
                continue;
            }

            sent++;
            silent = await ReadAsync(ownerId, since, llm, receiver, message, cancellationToken) ? 0 : silent + 1;
        }

        logger.LogInformation("Promises: round with {Messages} messages", sent);
        return ReadingAttempt.Completed;
    }

    /// <returns>False when the finder call brought no content at all</returns>
    private async Task<bool> ReadAsync(
        int ownerId, DateTime since, ConfiguredLlm first, ConfiguredLlm receiver, ReadingMessage message,
        CancellationToken cancellationToken)
    {
        var zone = clock.LocalTimeZone;
        var answer = await PromiseFindCall.AskAsync(model, receiver, message.SentUtc, zone, message.Text, cancellationToken);
        if (PromiseFindCall.Read(answer.Content, message.SentUtc, zone, message.Text) is not { } found)
        {
            await WithStoreAsync(store => store.MarkUnansweredAsync(ownerId, since, message.RunId, cancellationToken));
            return answer.Content is not null;
        }

        var kept = new List<Promise>();
        var guardAnswered = true;
        foreach (var line in found.Lines.Take(PromiseLimits.LinesPerMessage))
        {
            var free = await GuardRounds.FreeEveryTimeAsync(
                PromiseLimits.GuardAsks,
                async token =>
                {
                    var now = await GateAsync(ownerId, since, first, token);
                    if (!IsPresent(ownerId, message.RunId))
                    {
                        return false;
                    }

                    var verdict = (await PromiseGuardCall.AskAsync(model, now, line, token)).Content;
                    guardAnswered &= !string.IsNullOrWhiteSpace(verdict);
                    return PromiseGuardCall.Read(verdict) == PromiseGuardVerdict.Free;
                },
                cancellationToken);
            if (free)
            {
                kept.Add(new Promise
                {
                    Id = Guid.NewGuid(),
                    OwnerId = ownerId,
                    Matter = line.Matter,
                    DueOn = line.DueOn,
                    RunId = message.RunId,
                    QuoteStart = message.Text.IndexOf(line.Quote, StringComparison.Ordinal),
                    QuoteLength = line.Quote.Length,
                    SaidUtc = message.SentUtc,
                    FoundUtc = Now(),
                });
            }
        }

        await WithStoreAsync(store => store.StoreAsync(
            ownerId, since, message.RunId, kept, found.Named - kept.Count, guardAnswered, cancellationToken));
        return true;
    }

    private Task<ConfiguredLlm> GateAsync(int ownerId, DateTime since, ConfiguredLlm first, CancellationToken cancellationToken) =>
        _gate.PassAsync(
            ownerId, since, first,
            () => WithStoreAsync(async store => (await store.SwitchAsync(ownerId, cancellationToken))?.SinceUtc),
            cancellationToken);

    /// <summary>Whether the run still exists: nothing of a deleted conversation is sent any more.</summary>
    private bool IsPresent(int ownerId, Guid runId) =>
        runs.AllConversations(ownerId).Any(conversation => conversation.Any(run => run.Id == runId));

    private async Task<T> WithStoreAsync<T>(Func<IPromiseStore, Task<T>> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await step(scope.ServiceProvider.GetRequiredService<IPromiseStore>());
    }

    private async Task WithStoreAsync(Func<IPromiseStore, Task> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<IPromiseStore>());
    }

    private DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone);

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
