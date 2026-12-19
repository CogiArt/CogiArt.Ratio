// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The body of a candidate decision.
/// </summary>
/// <param name="Decision">Accept, Change or Reject (required)</param>
/// <param name="Text">The owner's text for Change, stored exactly as written</param>
public sealed record MemoryDecisionInput(MemoryCandidateDecision? Decision, string? Text);
