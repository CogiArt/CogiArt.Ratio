// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What the search answered.</summary>
/// <param name="Habits">The named habits whose evidence holds, in the order of the answer</param>
/// <param name="Named">How many the answer named</param>
public sealed record FoundHabits(IReadOnlyList<FoundHabit> Habits, int Named);
