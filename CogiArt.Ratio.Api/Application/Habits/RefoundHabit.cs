// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>A stored habit, not shown yet, that a later reading found again and the guard let pass again.</summary>
/// <param name="HabitId">The stored habit</param>
/// <param name="Found">The newer sentence with its evidence; both replace the stored ones together</param>
/// <param name="Card">What the owner is shown, or null when it is not shown this time</param>
public sealed record RefoundHabit(Guid HabitId, FoundHabit Found, HabitCard? Card);
