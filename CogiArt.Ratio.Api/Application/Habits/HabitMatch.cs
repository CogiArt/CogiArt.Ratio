// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// Tells by the evidence whether a named habit is a stored one: they share at least <see cref="HabitLimits.EvidenceShared"/> messages. Over
/// all pairs the one with the most shared messages comes first, then the one with the same sentence; every habit is matched once.
/// </summary>
public static class HabitMatch
{
    public static HabitMatches Of(IReadOnlyList<FoundHabit> named, IReadOnlyList<HabitWithEvidence> waiting)
    {
        var fresh = named.ToList();
        var left = waiting.ToList();
        var refound = new List<(FoundHabit, HabitWithEvidence)>();
        var pairs = named
            .SelectMany(habit => waiting.Select(stored => (Habit: habit, Stored: stored, Shared: Shared(habit, stored))))
            .Where(pair => pair.Shared >= HabitLimits.EvidenceShared)
            .OrderByDescending(pair => pair.Shared)
            .ThenByDescending(pair => IsSame(pair.Habit.Sentence, pair.Stored.Habit.Sentence));
        foreach (var (habit, stored, _) in pairs)
        {
            if (fresh.Contains(habit) && left.Remove(stored))
            {
                fresh.Remove(habit);
                refound.Add((habit, stored));
            }
        }

        return new HabitMatches(fresh, refound, left);
    }

    /// <summary>The stored habits that still count: every declined one, and a waiting one with enough readable evidence.</summary>
    public static IEnumerable<HabitWithEvidence> Live(IEnumerable<HabitWithEvidence> stored, IReadOnlySet<Guid> readableRunIds) =>
        stored
            .Select(entry => entry with { Evidence = entry.Evidence.Where(message => readableRunIds.Contains(message.RunId)).ToList() })
            .Where(entry => entry.Habit.State == HabitState.Declined || entry.Evidence.Count >= HabitLimits.EvidenceToStay);

    /// <summary>Whether two sentences are the same but for case and white space.</summary>
    public static bool IsSame(string first, string second) =>
        string.Equals(MemoryQuote.DuplicateKey(first), MemoryQuote.DuplicateKey(second), StringComparison.Ordinal);

    private static int Shared(FoundHabit habit, HabitWithEvidence stored) =>
        stored.Evidence.Count(entry => habit.NamedRunIds.Contains(entry.RunId));
}
