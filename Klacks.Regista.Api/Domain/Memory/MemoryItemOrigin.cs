// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// How an item came to be: a proposal the owner accepted, the owner's explicit command in their speech, or the card of a command whose
/// content was pasted (activated by the owner's click).
/// </summary>
public enum MemoryItemOrigin
{
    Proposed = 0,
    OwnerCommand = 1,
    PastedByCommand = 2,
}
