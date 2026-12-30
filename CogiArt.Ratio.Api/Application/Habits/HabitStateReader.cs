// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// Puts together the state of the reading for habits and the shown habits (scoped); it writes nothing. The owner's messages are read
/// live from their conversations; a habit with too few readable ones is left out of every list and count.
/// </summary>
/// <param name="store">The tables of the habits</param>
/// <param name="runner">Knows whether a reading is at work</param>
/// <param name="runs">The runs in memory</param>
/// <param name="model">The model of the memory pass</param>
/// <param name="clock">Its local zone is the one the hours are reckoned in</param>
public sealed class HabitStateReader(
    IHabitStore store, HabitRunner runner, OrchestrationRunStore runs, ReadingModel model, TimeProvider clock)
{
    private const string SegmentSeparator = "\n\n";

    public async Task<HabitStateView> ReadAsync(int ownerId, CancellationToken cancellationToken)
    {
        // Asked before the record is read and after it: a reading that ends in between has not failed.
        var wasAtWork = runner.IsAtWork(ownerId);
        var switched = await store.SwitchAsync(ownerId, cancellationToken);
        var readable = Readable(ownerId);
        var live = HabitMatch.Live(await store.HabitsAsync(ownerId, cancellationToken), readable.Keys.ToHashSet()).ToList();
        var llm = await model.ResolveAsync(cancellationToken);
        return new HabitStateView(
            switched?.SinceUtc is not null,
            switched?.SinceUtc,
            switched?.StoppedUtc is not null,
            llm is null ? null : new ReadingReceiverView(llm.ProviderName ?? llm.Provider.ProviderName, llm.ApiModelId),
            HabitLimits.MeasuredModel,
            clock.LocalTimeZone.Id,
            switched?.LastRoundUtc is { } started
                ? new HabitReadingView(
                    started, switched.LastCompletedUtc == started, switched.LastCompletedUtc != started && (wasAtWork || runner.IsAtWork(ownerId)),
                    switched.LastMessages, switched.LastLeftOut, switched.LastNamed, switched.LastNotKept)
                : null,
            new AnswerCount(switched?.WrongAnswers.Count ?? 0, switched?.WrongAnswers.Count(wrong => wrong) ?? 0),
            live.Count(entry => entry.Habit is { State: HabitState.Waiting, ShownUtc: null }),
            live.Count(entry => entry.Habit.State == HabitState.Declined),
            Views(live, readable));
    }

    public async Task<IReadOnlyList<HabitView>> ShownAsync(int ownerId, CancellationToken cancellationToken)
    {
        var readable = Readable(ownerId);
        return Views(HabitMatch.Live(await store.HabitsAsync(ownerId, cancellationToken), readable.Keys.ToHashSet()), readable);
    }

    private Dictionary<Guid, OrchestrationRunState> Readable(int ownerId) =>
        runs.AllConversations(ownerId).SelectMany(conversation => conversation).ToDictionary(run => run.Id);

    private static List<HabitView> Views(IEnumerable<HabitWithEvidence> live, IReadOnlyDictionary<Guid, OrchestrationRunState> readable) =>
        live
            .Where(entry => entry.Habit is { State: HabitState.Waiting, ShownUtc: not null, ShownSentence: not null })
            .OrderBy(entry => entry.Habit.ShownUtc).ThenBy(entry => entry.Habit.FoundUtc).ThenBy(entry => entry.Habit.Id)
            .Select(entry => new HabitView(
                entry.Habit.Id, entry.Habit.ShownSentence!, entry.Habit.Kind, entry.Habit.Keywords, entry.Habit.FoundUtc,
                entry.Habit.ShownUtc!.Value,
                entry.Evidence.Select(message => readable[message.RunId]).OrderByDescending(run => run.StartedUtc)
                    .Select(run => new HabitMessageView(
                        string.Join(SegmentSeparator, run.OwnerSegments.Select(segment => segment.Text)), run.StartedUtc, run.ConversationId, run.Id))
                    .ToList()))
            .ToList();
}
