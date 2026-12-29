// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The weekly reading of one owner (singleton, a scope of its own for every database step): the first call over the owner's new
/// usable messages, then the second question for every candidate, then one storing step. It holds no lock and not the owner's work
/// gate, so a message of the owner is answered as always. A failed first call fails the whole reading; a failed second call throws
/// away that candidate. <see cref="Cancel"/> ends a reading at work.
/// </summary>
/// <param name="scopes">Creates the scope of each database step</param>
/// <param name="runs">The runs in memory</param>
/// <param name="model">The model calls</param>
/// <param name="retention">How long conversations live, for the time a declined guess is kept</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Counts and exception types only</param>
public sealed class LongTurnReadingRunner(
    IServiceScopeFactory scopes, OrchestrationRunStore runs, ReadingModel model, IConversationRetention retention, TimeProvider clock,
    ILogger<LongTurnReadingRunner> logger)
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _atWork = new();

    /// <summary>Ends the owner's reading at work, if any: nothing more is sent and nothing of it is stored.</summary>
    /// <param name="ownerId">The owner</param>
    public void Cancel(int ownerId)
    {
        if (_atWork.TryGetValue(ownerId, out var source))
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                logger.LogDebug("Weekly reading: it had already ended");
            }
        }
    }

    /// <summary>Removes what outlived its time and shows waiting guesses.</summary>
    /// <param name="ownerId">The owner</param>
    public async Task TidyAsync(int ownerId, CancellationToken cancellationToken)
    {
        await PurgeAsync(cancellationToken);
        await WithStoreAsync(store => store.ReleaseAsync(ownerId, cancellationToken));
    }

    public async Task PurgeAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        var declined = await retention.ExpiredAtOrBeforeFreshAsync(now, cancellationToken) is { } cutoff
            ? (DateTime?)Earlier(cutoff, now.AddDays(-ReadingLimits.DeclinedMinDays))
            : null;
        await WithStoreAsync(store => store.PurgeAsync(declined, now.AddDays(-ReadingLimits.RecordKeptDays), cancellationToken));
    }

    /// <summary>What decides whether a reading is due; null when the switch is off.</summary>
    /// <param name="ownerId">The owner</param>
    public async Task<LongTurnHistory?> HistoryAsync(int ownerId, CancellationToken cancellationToken)
    {
        var (since, sent, completed) = await StateAsync(ownerId, cancellationToken);
        if (since is not { } beginning)
        {
            return null;
        }

        var unread = Unread(runs.AllConversations(ownerId), beginning, completed);
        return new LongTurnHistory(unread.Count == 0 ? null : unread[^1].SentUtc, null, sent?.StartedUtc);
    }

    /// <summary>Reads for the owner when the switch is on and no run is at work; whether it is due is not asked here.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="stopping">Cancelled when the app stops</param>
    public async Task<ReadingAttempt> RunAsync(int ownerId, CancellationToken stopping)
    {
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        if (!_atWork.TryAdd(ownerId, cancelled))
        {
            return ReadingAttempt.Busy;
        }

        try
        {
            return await ReadAsync(ownerId, cancelled.Token, stopping);
        }
        catch (OperationCanceledException) when (cancelled.IsCancellationRequested)
        {
            return ReadingAttempt.Cancelled;
        }
        finally
        {
            _atWork.TryRemove(ownerId, out _);
        }
    }

    private async Task<ReadingAttempt> ReadAsync(int ownerId, CancellationToken cancellationToken, CancellationToken stopping)
    {
        var (switchedSince, _, completed) = await StateAsync(ownerId, cancellationToken);
        if (switchedSince is not { } since)
        {
            return ReadingAttempt.SwitchedOff;
        }

        var now = Now();
        var conversations = runs.AllConversations(ownerId);
        if (conversations.Any(conversation => conversation.Any(run => run.IsUnfinished)))
        {
            return ReadingAttempt.Busy;
        }

        var usable = Unread(conversations, since, completed);
        if (usable.Count == 0)
        {
            return ReadingAttempt.NothingToRead;
        }

        if (await model.ResolveAsync(cancellationToken) is not { } llm)
        {
            return ReadingAttempt.NoModel;
        }

        var sent = usable.Take(ReadingLimits.MessagesPerCall * ReadingLimits.CallsPerReading).ToList();
        var reading = new MemoryReading
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            StartedUtc = now,
            LeftOutByLimit = usable.Count - sent.Count,
            Outcome = ReadingOutcome.Running,
        };
        await WithStoreAsync(store => store.SaveReadingAsync(reading, cancellationToken));
        try
        {
            var candidates = await NameAsync(reading, since, llm, sent, cancellationToken);
            if (candidates is null)
            {
                return await EndAsync(reading, ReadingOutcome.Failed, ReadingAttempt.Failed);
            }

            var proposals = await CheckAsync(reading, since, llm, candidates, cancellationToken);
            Finish(reading, ReadingOutcome.Completed);
            var stored = await WithStoreAsync(store => store.StoreAsync(reading, since, proposals, cancellationToken));
            if (!stored)
            {
                return await EndAsync(reading, ReadingOutcome.Cancelled, ReadingAttempt.Cancelled);
            }

            logger.LogInformation("Weekly reading: {Messages} messages, {Named} named, {Stored} stored", reading.Messages, reading.Named, reading.Stored);
            return ReadingAttempt.Completed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return await EndAsync(
                reading, stopping.IsCancellationRequested ? ReadingOutcome.Interrupted : ReadingOutcome.Cancelled, ReadingAttempt.Cancelled);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Weekly reading failed ({ExceptionType})", exception.GetType().Name);
            return await EndAsync(reading, ReadingOutcome.Failed, ReadingAttempt.Failed);
        }
    }

    private Task<(DateTime? Since, MemoryReading? Sent, MemoryReading? Completed)> StateAsync(
        int ownerId, CancellationToken cancellationToken) =>
        WithStoreAsync(async store => (
            (await store.LongTurnSwitchAsync(ownerId, cancellationToken))?.LongTurnsSinceUtc,
            await store.LastSentReadingAsync(ownerId, cancellationToken),
            await store.LastCompletedReadingAsync(ownerId, cancellationToken)));

    /// <summary>The usable messages sent after the beginning and after the last completed reading, newest first.</summary>
    private static IReadOnlyList<ReadingMessage> Unread(
        IReadOnlyList<IReadOnlyList<OrchestrationRunState>> conversations, DateTime since, MemoryReading? completed) =>
        ReadingMessages.Usable(conversations, completed?.StartedUtc > since ? completed.StartedUtc : since);

    private async Task<List<(ReadingMessage Message, LongTurnMatter Matter)>?> NameAsync(
        MemoryReading reading, DateTime since, ConfiguredLlm llm, IReadOnlyList<ReadingMessage> sent, CancellationToken cancellationToken)
    {
        var candidates = new List<(ReadingMessage, LongTurnMatter)>();
        foreach (var chunk in sent.Chunk(ReadingLimits.MessagesPerCall))
        {
            reading.Calls++;
            await WithStoreAsync(store => store.SaveReadingAsync(reading, cancellationToken));
            var receiver = await GateAsync(reading, since, llm, cancellationToken);
            var present = PresentRunIds(reading.OwnerId);
            var batch = chunk.Where(message => present.Contains(message.RunId)).ToArray();
            if (batch.Length == 0)
            {
                reading.Calls--;
                continue;
            }

            reading.Messages += batch.Length;
            reading.Characters += batch.Sum(message => message.Text.Length);
            var answer = await AskAsync(
                reading, receiver, ReadingInstructions.LongTurns, LongTurnCall.Question(batch), ReadingLimits.LongTurnMaxOutputTokens,
                ReadingLimits.LongTurnTimeoutSeconds, cancellationToken);
            if (answer is null || LongTurnCall.Read(answer, batch.Select(message => message.Text).ToList()) is not { } named)
            {
                return null;
            }

            reading.Named += named.Named;
            reading.DiscardedInvalid += named.Named - named.Matters.Count;
            candidates.AddRange(named.Matters.Select(matter => (batch[matter.Message], matter)));
        }

        return candidates;
    }

    private async Task<List<GuessProposal>> CheckAsync(
        MemoryReading reading, DateTime since, ConfiguredLlm llm, IReadOnlyList<(ReadingMessage Message, LongTurnMatter Matter)> candidates,
        CancellationToken cancellationToken)
    {
        var proposals = new List<GuessProposal>();
        reading.OverCandidateLimit = Math.Max(0, candidates.Count - ReadingLimits.CandidatesPerReading);
        foreach (var (message, matter) in candidates.Take(ReadingLimits.CandidatesPerReading))
        {
            var guesses = await StoredGuessesAsync(reading.OwnerId, cancellationToken);
            var key = MemoryQuote.DuplicateKey(matter.Matter);
            if (proposals.Select(proposal => proposal.Matter).Concat(guesses.Select(guess => guess.Matter))
                .Any(known => MemoryQuote.DuplicateKey(known) == key))
            {
                reading.BlockedSame++;
                continue;
            }

            var active = await ActiveItemsAsync(reading.OwnerId, cancellationToken);
            var (stored, evidence) = await WithStoreAsync(async store => (
                await store.GuessesAsync(reading.OwnerId, cancellationToken), await store.EvidenceAsync(reading.OwnerId, cancellationToken)));
            reading.Calls++;
            await WithStoreAsync(store => store.SaveReadingAsync(reading, cancellationToken));
            var receiver = await GateAsync(reading, since, llm, cancellationToken);
            var present = PresentRunIds(reading.OwnerId);
            if (!present.Contains(message.RunId))
            {
                reading.Calls--;
                reading.EvidenceGone++;
                continue;
            }

            var entries = Entries(
                proposals.Where(proposal => present.Contains(proposal.RunId)), GuessReader.Live(stored, evidence, present), active);
            var answer = await AskAsync(
                reading, receiver, ReadingInstructions.SecondQuestion,
                SecondQuestionCall.Question(GuessSentence.Of(matter.Turn, matter.Matter), message.Text, entries),
                ReadingLimits.SecondMaxOutputTokens, ReadingLimits.SecondTimeoutSeconds, cancellationToken);
            switch (SecondQuestionCall.Read(answer, entries.Count))
            {
                case SecondVerdict.Clear:
                    proposals.Add(new GuessProposal(matter.Matter, matter.Turn, message.RunId, message.ConversationId));
                    break;
                case SecondVerdict.Subject:
                    reading.BlockedSubject++;
                    break;
                case SecondVerdict.Same:
                    reading.BlockedSame++;
                    break;
                case SecondVerdict.Against:
                    reading.BlockedAgainst++;
                    break;
                default:
                    reading.BlockedUnclear++;
                    break;
            }
        }

        return proposals;
    }

    /// <summary>
    /// Asked directly before every call: the switch with its beginning and the receiving model, both read anew. When the switch is off
    /// or was set again, or another provider or model would answer than at the start, the reading is cancelled. The call already
    /// counted on the reading is taken off again when nothing is sent.
    /// </summary>
    private async Task<ConfiguredLlm> GateAsync(MemoryReading reading, DateTime since, ConfiguredLlm first, CancellationToken cancellationToken)
    {
        var sent = false;
        try
        {
            var switched = await WithStoreAsync(store => store.LongTurnSwitchAsync(reading.OwnerId, cancellationToken));
            var now = await model.ResolveAsync(cancellationToken);
            if (switched?.LongTurnsSinceUtc != since || now is null || Receiver(now) != Receiver(first))
            {
                Cancel(reading.OwnerId);
            }

            cancellationToken.ThrowIfCancellationRequested();
            sent = true;
            return now!;
        }
        finally
        {
            if (!sent)
            {
                reading.Calls--;
            }
        }
    }

    private static (string, string?, string?, string?, string) Receiver(ConfiguredLlm llm) =>
        (llm.Provider.ProviderName, llm.ProviderName, llm.ProviderAddress, llm.LocalCandidateBaseUrl, llm.ApiModelId);

    /// <summary>
    /// The entries of the second question, at most <see cref="ReadingLimits.EntriesMax"/>: the guesses of this reading, the stored
    /// guesses newest first, then the active projects the owner did not paste, newest first. Never another kind, never a fact.
    /// </summary>
    private static IReadOnlyList<SecondQuestionEntry> Entries(
        IEnumerable<GuessProposal> proposals, IReadOnlyList<MemoryGuess> guesses, IReadOnlyList<MemoryItem> active) =>
        proposals
            .Select(proposal => new SecondQuestionEntry(SecondQuestionStates.Waiting, GuessSentence.Of(proposal.Turn, proposal.Matter)))
            .Concat(guesses.Select(guess => new SecondQuestionEntry(
                guess.State == GuessState.Declined ? SecondQuestionStates.Declined : SecondQuestionStates.Waiting,
                GuessSentence.Of(guess.Turn, guess.Matter))))
            .Concat(active
                .Where(item => item.Kind == MemoryKind.Project && item.Origin != MemoryItemOrigin.PastedByCommand && !item.IsOwnerFact)
                .OrderByDescending(item => item.ChangedUtc)
                .Select(item => new SecondQuestionEntry(SecondQuestionStates.Active, MemoryQuote.Normalize(item.Text))))
            .Take(ReadingLimits.EntriesMax)
            .ToList();

    private async Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActiveItemsAsync(ownerId, cancellationToken);
    }

    private async Task<IReadOnlyList<MemoryGuess>> StoredGuessesAsync(int ownerId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<GuessReader>().StoredAsync(ownerId, cancellationToken);
    }

    /// <summary>The runs that still exist, asked directly before a call: nothing of a deleted conversation is sent any more.</summary>
    private HashSet<Guid> PresentRunIds(int ownerId) =>
        runs.AllConversations(ownerId).SelectMany(conversation => conversation).Select(run => run.Id).ToHashSet();

    private async Task<string?> AskAsync(
        MemoryReading reading, ConfiguredLlm llm, string instructions, string question, int maxTokens, int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        var answer = await model.AskAsync(llm, instructions, question, maxTokens, timeoutSeconds, cancellationToken);
        reading.InputTokens += answer.InputTokens;
        reading.OutputTokens += answer.OutputTokens;
        return answer.Content;
    }

    private async Task<ReadingAttempt> EndAsync(MemoryReading reading, ReadingOutcome outcome, ReadingAttempt attempt)
    {
        Finish(reading, outcome);
        reading.Stored = 0;
        await WithStoreAsync(store => store.SaveReadingAsync(reading, CancellationToken.None));
        return attempt;
    }

    private void Finish(MemoryReading reading, ReadingOutcome outcome)
    {
        reading.Outcome = outcome;
        reading.Seconds = (int)(Now() - reading.StartedUtc).TotalSeconds;
    }

    private async Task<T> WithStoreAsync<T>(Func<IReadingStore, Task<T>> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await step(scope.ServiceProvider.GetRequiredService<IReadingStore>());
    }

    private async Task WithStoreAsync(Func<IReadingStore, Task> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<IReadingStore>());
    }

    private static DateTime Earlier(DateTime first, DateTime second) => first < second ? first : second;

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
