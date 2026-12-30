// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What is written on a habit when it is first shown.</summary>
/// <param name="Sentence">The sentence in the owner's language</param>
/// <param name="Kind">The proposed kind, or null when the owner has to choose</param>
/// <param name="Keywords">The proposed keywords of a project</param>
public sealed record HabitCard(string Sentence, MemoryKind? Kind, IReadOnlyList<string> Keywords);
