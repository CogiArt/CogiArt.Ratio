// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// How the proposals of one conversation are shown, by their number (borders in <c>MemoryLimits</c>): all as cards, at most two cards
/// and a line with the number of the others, or one collecting card. Stored as text on the candidate (null: handed out before this existed).
/// </summary>
public enum MemoryDose
{
    Few = 1,
    Normal = 2,
    Many = 3,
}
