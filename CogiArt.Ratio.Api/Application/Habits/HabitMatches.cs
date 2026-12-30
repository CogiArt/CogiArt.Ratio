// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What a search named, held against what is stored.</summary>
/// <param name="New">Named ones without a stored counterpart</param>
/// <param name="Refound">Named ones with the stored habit they repeat</param>
/// <param name="NotNamed">Stored ones the search did not name</param>
public sealed record HabitMatches(
    IReadOnlyList<FoundHabit> New, IReadOnlyList<(FoundHabit Found, HabitWithEvidence Stored)> Refound, IReadOnlyList<HabitWithEvidence> NotNamed);
