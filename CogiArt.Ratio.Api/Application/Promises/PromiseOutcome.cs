// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>What a click did: nothing, the decision, or the decision that also made the counter stop the reading.</summary>
public enum PromiseOutcome
{
    NotFound,
    Decided,
    Halted,
}
