// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// Tells by the evidence alone, never by the wording, whether a named habit is a stored one: they share at least
/// <see cref="HabitLimits.EvidenceShared"/> messages. Every stored habit is matched once, with the most shared messages first.
/// </summary>
public static class HabitMatch
{
    public static HabitMatches Of(IReadOnlyList<FoundHabit> named, IReadOnlyList<HabitWithEvidence> waiting)
    {
        var left = waiting.ToList();
        var fresh = new List<FoundHabit>();
        var refound = new List<(FoundHabit, HabitWithEvidence)>();
        foreach (var habit in named)
        {
            var best = waiting.MaxBy(stored => Shared(habit, stored));
            if (best is null || Shared(habit, best) < HabitLimits.EvidenceShared)
            {
                fresh.Add(habit);
            }
            else if (left.Remove(best))
            {
                refound.Add((habit, best));
            }
        }

        return new HabitMatches(fresh, refound, left);
    }

    /// <summary>The stored habits that still count: every declined one, and a waiting one with enough readable evidence.</summary>
    public static IEnumerable<HabitWithEvidence> Live(IEnumerable<HabitWithEvidence> stored, IReadOnlySet<Guid> readableRunIds) =>
        stored
            .Select(entry => entry with { Evidence = entry.Evidence.Where(message => readableRunIds.Contains(message.RunId)).ToList() })
            .Where(entry => entry.Habit.State == HabitState.Declined || entry.Evidence.Count >= HabitLimits.EvidenceToStay);

    private static int Shared(FoundHabit habit, HabitWithEvidence stored) =>
        stored.Evidence.Count(entry => habit.Messages.Any(message => message.RunId == entry.RunId));
}
