// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What a change of the memory came to: done; the item or waiting candidate is unknown to this owner; the text is empty or too long;
/// the items block would pass its cap (the owner must choose what can go); the state does not allow it (an active item or a waiting
/// candidate cannot be deleted); the same text already applies; or the item a change proposal replaces was edited or withdrawn after the card was made (nothing is changed).
/// </summary>
public enum MemoryOutcome
{
    Done = 0,
    NotFound = 1,
    TextInvalid = 2,
    CapReached = 3,
    NotAllowed = 4,
    Duplicate = 5,
    ReplacedItemChanged = 6,
    KeywordsInvalid = 7,
}
