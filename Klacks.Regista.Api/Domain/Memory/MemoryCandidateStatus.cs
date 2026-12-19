// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// Where a candidate stands: waiting for the owner, accepted as proposed, accepted with the owner's own text, rejected (never proposed
/// again), or expired after 90 days without an answer.
/// </summary>
public enum MemoryCandidateStatus
{
    Waiting = 0,
    Accepted = 1,
    Changed = 2,
    Rejected = 3,
    Expired = 4,
}
