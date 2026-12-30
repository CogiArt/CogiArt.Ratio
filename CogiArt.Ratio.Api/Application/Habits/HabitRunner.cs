// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Preferences;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// The weekly reading for habits of one owner (singleton, a scope of its own for every database step): one search over all kept usable
/// messages, then the guard for every habit that would be stored or renewed, then kind and sentence for the few that are shown, then
/// one storing step. It holds no lock while it waits for the provider. Directly before every call the switch, its beginning and the
/// model are read anew; a change cancels the reading and nothing of it is stored. <see cref="Cancel"/> ends a reading at work.
/// </summary>
/// <param name="scopes">Creates the scope of each database step</param>
/// <param name="runs">The runs in memory</param>
/// <param name="model">The model calls</param>
/// <param name="retention">How long conversations live, for the time a declined habit is kept</param>
/// <param name="clock">The time source and the zone the days are reckoned in</param>
/// <param name="logger">Counts only</param>
public sealed class HabitRunner(
    IServiceScopeFactory scopes, OrchestrationRunStore runs, ReadingModel model, IConversationRetention retention, TimeProvider clock,
    ILogger<HabitRunner> logger)
{
    private readonly ReadingGate _gate = new(model, logger);

    /// <summary>Ends the owner's reading at work, if any: nothing more is sent and nothing of it is stored.</summary>
    /// <param name="ownerId">The owner</param>
    public void Cancel(int ownerId) => _gate.Cancel(ownerId);

    /// <summary>Whether a reading of the owner is at work and was not ended.</summary>
    /// <param name="ownerId">The owner</param>
    public bool IsAtWork(int ownerId) => _gate.IsAtWork(ownerId);

    /// <summary>Removes declined habits that outlived their time, and what an earlier owner left.</summary>
    public async Task PurgeAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        var latest = now.AddDays(-ReadingLimits.DeclinedMinDays);
        var expired = await retention.ExpiredAtOrBeforeFreshAsync(now, cancellationToken);
        await WithStoreAsync(store => store.PurgeAsync(expired > latest ? latest : expired, cancellationToken));
    }

    /// <summary>
    /// What decides whether a reading is due: enough new usable messages since the last completed one, not before the switch was turned
    /// on. Null when the switch is off.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    public async Task<LongTurnHistory?> HistoryAsync(int ownerId, CancellationToken cancellationToken)
    {
        var switched = await WithStoreAsync(store => store.SwitchAsync(ownerId, cancellationToken));
        if (switched?.SinceUtc is not { } since)
        {
            return null;
        }

        var unread = ReadingMessages.Usable(runs.AllConversations(ownerId), switched.LastCompletedUtc ?? DateTime.MinValue);
        DateTime? due = unread.Count < HabitLimits.NewMessagesToRead ? null : unread[^HabitLimits.NewMessagesToRead].SentUtc;
        return new LongTurnHistory(due < since ? since : due, null, switched.LastRoundUtc);
    }

    /// <summary>Reads for the owner when the switch is on and no run is at work; whether it is due is not asked here.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="stopping">Cancelled when the app stops</param>
    public Task<ReadingAttempt> RunAsync(int ownerId, CancellationToken stopping) =>
        _gate.RunAsync(ownerId, token => ReadAsync(ownerId, token), stopping);

    private async Task<ReadingAttempt> ReadAsync(int ownerId, CancellationToken cancellationToken)
    {
        var switched = await WithStoreAsync(store => store.SwitchAsync(ownerId, cancellationToken));
        if (switched?.SinceUtc is not { } since)
        {
            return ReadingAttempt.SwitchedOff;
        }

        if (runs.AllConversations(ownerId).Any(conversation => conversation.Any(run => run.IsUnfinished)))
        {
            return ReadingAttempt.Busy;
        }

        var usable = Usable(ownerId);
        if (usable.Count == 0)
        {
            return ReadingAttempt.NothingToRead;
        }

        if (await model.ResolveAsync(cancellationToken) is not { } first)
        {
            return ReadingAttempt.NoModel;
        }

        var reading = new HabitRound(ownerId, since, Now(), first);
        var whole = HabitMessages.Fitting(usable).Select(message => message.RunId).ToHashSet();
        var fitting = HabitMessages.Fitting(usable, retry: switched.LastRoundUtc != switched.LastCompletedUtc);
        var receiver = await GateAsync(reading, cancellationToken);
        if (!await WithStoreAsync(store => store.BeginAsync(
                ownerId, since, reading.StartedUtc, fitting.Count, usable.Count - fitting.Count, cancellationToken)))
        {
            return ReadingAttempt.Cancelled;
        }

        var present = PresentRunIds(ownerId);
        var sent = fitting.Where(message => present.Contains(message.RunId)).ToList();
        if (sent.Count == 0)
        {
            return ReadingAttempt.NothingToRead;
        }

        var answer = await model.AskAsync(
            receiver, HabitInstructions.Find, HabitFindCall.Question(sent, clock.LocalTimeZone), HabitLimits.FindMaxOutputTokens,
            HabitLimits.FindTimeoutSeconds, cancellationToken);
        if (HabitFindCall.Read(answer.Content, sent) is not { } found)
        {
            logger.LogWarning("Habits: the search over {Messages} messages gave no usable answer", sent.Count);
            return ReadingAttempt.Failed;
        }

        var result = await CheckAsync(reading, whole, sent, found, cancellationToken);
        if (!await WithStoreAsync(store => store.StoreAsync(ownerId, since, reading.StartedUtc, result, cancellationToken)))
        {
            return ReadingAttempt.Cancelled;
        }

        logger.LogInformation(
            "Habits: {Messages} messages, {Named} named, {Added} new, {Refound} found again, {InputTokens} and {OutputTokens} tokens in the search",
            sent.Count, result.Named, result.Added.Count, result.Refound.Count, answer.InputTokens, answer.OutputTokens);
        return ReadingAttempt.Completed;
    }

    /// <param name="whole">
    /// What a whole reading would have sent when this one began. A waiting habit is lost only against it: neither half a reading nor what
    /// the owner writes meanwhile drops one.
    /// </param>
    private async Task<HabitReadingResult> CheckAsync(
        HabitRound reading, IReadOnlySet<Guid> whole, IReadOnlyList<ReadingMessage> sent, FoundHabits found, CancellationToken cancellationToken)
    {
        var read = sent.Select(message => message.RunId).ToHashSet();
        var waiting = await WaitingAsync(reading.OwnerId, cancellationToken);
        var lost = waiting.Where(stored => stored.Habit.ShownUtc is null
            && stored.Evidence.Count(entry => whole.Contains(entry.RunId)) < HabitLimits.EvidenceShared).ToList();
        var matches = HabitMatch.Of(found.Habits, waiting.Except(lost).ToList());
        var seen = new List<Guid>();
        var dropped = lost.Select(stored => stored.Habit.Id).ToList();
        var again = new List<(HabitWithEvidence Stored, FoundHabit Found)>();
        foreach (var (habit, stored) in matches.Refound)
        {
            if (stored.Habit.ShownUtc is not null)
            {
                seen.Add(stored.Habit.Id);
                continue;
            }

            switch (await GuardAsync(reading, habit, again.Select(entry => entry.Found).ToList(), [.. dropped, stored.Habit.Id], cancellationToken))
            {
                case SecondVerdict.Clear:
                    again.Add((stored, habit));
                    break;
                case SecondVerdict.Unclear:
                    seen.Add(stored.Habit.Id);
                    break;
                default:
                    dropped.Add(stored.Habit.Id);
                    break;
            }
        }

        var added = new List<FoundHabit>();
        foreach (var habit in matches.New.Take(HabitLimits.NewPerReading))
        {
            if (await GuardAsync(reading, habit, added, dropped, cancellationToken) == SecondVerdict.Clear)
            {
                added.Add(habit);
            }
        }

        var refound = new List<RefoundHabit>();
        var places = HabitLimits.ShownPerReading;
        foreach (var (stored, habit) in again.OrderByDescending(entry => entry.Found.Messages.Count).ThenBy(entry => entry.Stored.Habit.FoundUtc))
        {
            var card = places-- > 0 ? await CardAsync(reading, habit, cancellationToken) : null;
            refound.Add(new RefoundHabit(stored.Habit.Id, habit, card));
        }

        var missed = matches.NotNamed
            .Where(stored => stored.Habit.ShownUtc is null && stored.Evidence.All(entry => read.Contains(entry.RunId)))
            .Select(stored => stored.Habit.Id)
            .ToList();
        return new HabitReadingResult(added, refound, seen, missed, dropped, found.Named);
    }

    /// <summary>
    /// Asks the guard up to three times; only three clear answers are clear. Without time left or evidence it is unclear. A sentence that
    /// stands already, also as declined, is not asked about.
    /// </summary>
    /// <param name="added">What this reading has let pass so far</param>
    /// <param name="ignoredIds">Stored habits that do not count: the one asked about and those this reading removes</param>
    private async Task<SecondVerdict> GuardAsync(
        HabitRound reading, FoundHabit habit, IReadOnlyList<FoundHabit> added, IReadOnlyCollection<Guid> ignoredIds,
        CancellationToken cancellationToken)
    {
        var verdict = SecondVerdict.Unclear;
        await GuardRounds.FreeEveryTimeAsync(
            HabitLimits.GuardAsks,
            async token =>
            {
                var active = await ActiveItemsAsync(reading.OwnerId, token);
                var stored = (await WithStoreAsync(store => store.HabitsAsync(reading.OwnerId, token)))
                    .Where(entry => !ignoredIds.Contains(entry.Habit.Id))
                    .ToList();
                if (added.Select(entry => entry.Sentence).Concat(stored.Select(entry => entry.Habit.Sentence))
                    .Concat(active.Select(item => item.Text)).Any(sentence => HabitMatch.IsSame(sentence, habit.Sentence)))
                {
                    verdict = SecondVerdict.Same;
                    return false;
                }

                var answer = await AskAsync(
                    reading, habit, HabitInstructions.Guard,
                    present =>
                    {
                        var entries = Entries(added, stored, active, present);
                        return (SecondQuestionCall.Question(habit.Sentence, habit.Messages.Select(message => message.Text).ToList(), entries), entries.Count);
                    },
                    token);
                verdict = SecondQuestionCall.Read(answer.Content, habit.Messages.Count, answer.Entries);
                return verdict == SecondVerdict.Clear;
            },
            cancellationToken);
        return verdict;
    }

    /// <returns>Null when the sentence could not be carried over; the habit is not shown then</returns>
    private async Task<HabitCard?> CardAsync(HabitRound reading, FoundHabit habit, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var preference = await scope.ServiceProvider.GetRequiredService<IOwnerPreferenceRepository>().FindAsync(reading.OwnerId, cancellationToken);
        var language = preference?.UiLanguage ?? UiLanguages.En;
        var said = await AskAsync(
            reading, habit, HabitInstructions.Translate, _ => (HabitSentenceCall.Question(language, habit.Sentence), 0), cancellationToken);
        if (HabitSentenceCall.Read(said.Content, habit.Sentence) is not { } sentence)
        {
            return null;
        }

        var sorted = await AskAsync(reading, habit, HabitInstructions.Kind, _ => (HabitKindCall.Question(habit), 0), cancellationToken);
        var kind = HabitKindCall.Read(sorted.Content);
        return new HabitCard(sentence, kind.Kind, kind.Keywords);
    }

    /// <summary>One small call about a habit; no content when its time is over or a message of the habit no longer exists.</summary>
    private async Task<(string? Content, int Entries)> AskAsync(
        HabitRound reading, FoundHabit habit, string instructions, Func<IReadOnlySet<Guid>, (string Question, int Entries)> question,
        CancellationToken cancellationToken)
    {
        var receiver = await GateAsync(reading, cancellationToken);
        var present = PresentRunIds(reading.OwnerId);
        if (Now() - reading.StartedUtc > TimeSpan.FromMinutes(HabitLimits.ReadingMaxMinutes)
            || habit.Messages.Any(message => !present.Contains(message.RunId)))
        {
            return (null, 0);
        }

        var (text, entries) = question(present);
        var answer = await model.AskAsync(
            receiver, instructions, text, HabitLimits.CheckMaxOutputTokens, HabitLimits.CheckTimeoutSeconds, cancellationToken);
        return (answer.Content, entries);
    }

    private Task<ConfiguredLlm> GateAsync(HabitRound reading, CancellationToken cancellationToken) =>
        _gate.PassAsync(
            reading.OwnerId, reading.SinceUtc, reading.First,
            () => WithStoreAsync(async store => (await store.SwitchAsync(reading.OwnerId, cancellationToken))?.SinceUtc),
            cancellationToken);

    /// <summary>
    /// The entries of the guard's question, at most <see cref="ReadingLimits.EntriesMax"/>: the habits this reading adds, the stored
    /// ones, then the active preferences, rules and projects the owner did not paste, newest first. Never a fact about the owner.
    /// </summary>
    private static IReadOnlyList<SecondQuestionEntry> Entries(
        IEnumerable<FoundHabit> added, IEnumerable<HabitWithEvidence> stored, IEnumerable<MemoryItem> active, IReadOnlySet<Guid> present) =>
        added
            .Where(habit => habit.Messages.All(message => present.Contains(message.RunId)))
            .Select(habit => new SecondQuestionEntry(SecondQuestionStates.Waiting, habit.Sentence))
            .Concat(HabitMatch.Live(stored, present).OrderByDescending(entry => entry.Habit.FoundUtc).Select(entry => new SecondQuestionEntry(
                entry.Habit.State == HabitState.Declined ? SecondQuestionStates.Declined : SecondQuestionStates.Waiting,
                entry.Habit.Sentence)))
            .Concat(active
                .Where(item => item.Kind is MemoryKind.Preference or MemoryKind.Rule or MemoryKind.Project
                    && item.Origin != MemoryItemOrigin.PastedByCommand && !item.IsOwnerFact)
                .OrderByDescending(item => item.ChangedUtc)
                .Select(item => new SecondQuestionEntry(SecondQuestionStates.Active, MemoryQuote.Normalize(item.Text))))
            .Take(ReadingLimits.EntriesMax)
            .ToList();

    private async Task<IReadOnlyList<HabitWithEvidence>> WaitingAsync(int ownerId, CancellationToken cancellationToken)
    {
        var stored = await WithStoreAsync(store => store.HabitsAsync(ownerId, cancellationToken));
        return HabitMatch.Live(stored, PresentRunIds(ownerId)).Where(entry => entry.Habit.State == HabitState.Waiting).ToList();
    }

    private async Task<IReadOnlyList<MemoryItem>> ActiveItemsAsync(int ownerId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMemoryStore>().ActiveItemsAsync(ownerId, cancellationToken);
    }

    private IReadOnlyList<ReadingMessage> Usable(int ownerId) => ReadingMessages.Usable(runs.AllConversations(ownerId), DateTime.MinValue);

    /// <summary>The runs that still exist, asked directly before a call: nothing of a deleted conversation is sent any more.</summary>
    private HashSet<Guid> PresentRunIds(int ownerId) =>
        runs.AllConversations(ownerId).SelectMany(conversation => conversation).Select(run => run.Id).ToHashSet();

    private async Task<T> WithStoreAsync<T>(Func<IHabitStore, Task<T>> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await step(scope.ServiceProvider.GetRequiredService<IHabitStore>());
    }

    private async Task WithStoreAsync(Func<IHabitStore, Task> step)
    {
        await using var scope = scopes.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<IHabitStore>());
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
