// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The owner's answer to a candidate: take its text, take the owner's own text instead, or reject it.
/// </summary>
public enum MemoryCandidateDecision
{
    Accept = 0,
    Change = 1,
    Reject = 2,
}
