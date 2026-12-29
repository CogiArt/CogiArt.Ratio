// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>What came of the owner's click: done, no such line, or not possible in its present state.</summary>
public enum OpenItemOutcome
{
    Decided,
    NotFound,
    NotAllowed,
}
