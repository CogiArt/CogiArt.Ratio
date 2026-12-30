// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>A supposed habit as the owner is asked about it.</summary>
/// <param name="Id">The habit</param>
/// <param name="Sentence">The sentence in the owner's language; an unchanged yes stores exactly this</param>
/// <param name="Kind">The proposed kind, or null when the owner has to choose</param>
/// <param name="Keywords">The proposed keywords of a project</param>
/// <param name="FoundUtc">When it was found first</param>
/// <param name="ShownUtc">When it was shown first</param>
/// <param name="Messages">The messages it rests on, newest first</param>
public sealed record HabitView(
    Guid Id, string Sentence, MemoryKind? Kind, IReadOnlyList<string> Keywords, DateTime FoundUtc, DateTime ShownUtc,
    IReadOnlyList<HabitMessageView> Messages);
