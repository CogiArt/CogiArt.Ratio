// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// How a candidate came to be: proposed by the pass from the owner's speech (counts toward the two offers and the measure of
/// success), or the card of an explicit command whose content was pasted (offered at once, counted nowhere).
/// </summary>
public enum MemoryCandidateOrigin
{
    Proposed = 0,
    PastedByCommand = 1,
}
