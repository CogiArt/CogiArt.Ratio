// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// What a memory item or candidate is: a personal preference of the owner, a rule of how things are always done, a fact about one of the owner's
/// projects or about one customer or supplier of the owner's business (terms included), or a decision the owner took. The last two are anchored: they stand in a run's prompt only when selected by keywords.
/// </summary>
public enum MemoryKind
{
    Preference = 0,
    Rule = 1,
    Project = 2,
    Decision = 3,
}
