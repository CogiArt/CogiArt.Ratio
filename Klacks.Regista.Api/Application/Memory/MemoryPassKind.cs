// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What the pass reads in a sentence of the owner: a one-off wish for this request only (never stored), a preference, a rule, a fact
/// about one of the owner's projects, or a decision the owner took.
/// </summary>
public enum MemoryPassKind
{
    OneOff = 0,
    Preference = 1,
    Rule = 2,
    Project = 3,
    Decision = 4,
}
