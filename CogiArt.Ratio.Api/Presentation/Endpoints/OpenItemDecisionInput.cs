// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>The owner's click on a line of "Still open".</summary>
/// <param name="Decision">Done, not needed or undo</param>
public sealed record OpenItemDecisionInput(OpenItemDecision? Decision);
