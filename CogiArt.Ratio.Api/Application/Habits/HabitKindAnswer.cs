// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The proposed kind of a habit; without a clear answer the owner chooses.</summary>
/// <param name="Kind">Preference, project or null</param>
/// <param name="Keywords">The keywords of a project, else empty</param>
public sealed record HabitKindAnswer(MemoryKind? Kind, IReadOnlyList<string> Keywords)
{
    public static HabitKindAnswer Unclear { get; } = new(null, []);
}
