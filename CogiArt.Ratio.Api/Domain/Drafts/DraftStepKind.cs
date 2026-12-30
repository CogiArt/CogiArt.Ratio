// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Drafts;

/// <summary>What a run did with one order of Dictor. Stored as its name.</summary>
public enum DraftStepKind
{
    /// <summary>The first draft of the order was written through Ratio.</summary>
    Written = 0,

    /// <summary>Dictor asked back in place of a draft.</summary>
    AskedBack = 1,

    /// <summary>A new draft took the place of an earlier one.</summary>
    Revised = 2,
}
