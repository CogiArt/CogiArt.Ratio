// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>Everything one reading stores, in one transaction.</summary>
/// <param name="Added">New habits; none of them is shown</param>
/// <param name="Refound">Stored ones found again, not shown before</param>
/// <param name="SeenIds">Stored ones that were named again and stay as they are</param>
/// <param name="MissedIds">Stored ones that were not named although all their evidence was read; never a shown one</param>
/// <param name="DroppedIds">Stored ones the guard no longer lets pass, or whose evidence no longer fits into a reading</param>
/// <param name="Named">How many habits the search named</param>
public sealed record HabitReadingResult(
    IReadOnlyList<FoundHabit> Added, IReadOnlyList<RefoundHabit> Refound, IReadOnlyList<Guid> SeenIds, IReadOnlyList<Guid> MissedIds,
    IReadOnlyList<Guid> DroppedIds, int Named);
