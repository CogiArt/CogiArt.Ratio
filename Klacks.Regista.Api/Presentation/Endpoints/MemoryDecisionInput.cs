// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The body of a candidate decision.
/// </summary>
/// <param name="Decision">Accept, Change or Reject (required)</param>
/// <param name="Text">The owner's text for Change, stored exactly as written</param>
/// <param name="Keywords">For Change: the owner's keywords (replace the candidate's; absent keeps them); a null element is refused</param>
/// <param name="Kind">For Change: the owner's kind (absent keeps the candidate's); an undefined value is a bad body</param>
public sealed record MemoryDecisionInput(MemoryCandidateDecision? Decision, string? Text, IReadOnlyList<string?>? Keywords = null, MemoryKind? Kind = null);
