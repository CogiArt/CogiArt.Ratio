// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What the window that sent a message says it can show: a help for the wording and the offer, never a right.
/// </summary>
public enum PageReach
{
    /// <summary>No page at all.</summary>
    None,

    /// <summary>Ratio's own pages.</summary>
    Own,

    /// <summary>Ratio's own pages, and settings and profile of the other apps.</summary>
    Sections,

    /// <summary>Every page of the list.</summary>
    All,
}
