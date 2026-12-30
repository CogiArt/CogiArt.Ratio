// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>A stored habit with the messages it rests on.</summary>
/// <param name="Habit">The row</param>
/// <param name="Evidence">Its evidence; none for a declined one</param>
public sealed record HabitWithEvidence(MemoryHabit Habit, IReadOnlyList<MemoryHabitEvidence> Evidence);
