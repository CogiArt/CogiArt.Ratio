// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>The record of one weekly reading (table <c>memory_readings</c>): counts, times and the outcome, never any content.</summary>
public sealed class MemoryReading
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public DateTime StartedUtc { get; set; }

    public int Seconds { get; set; }

    public int Messages { get; set; }

    public int Characters { get; set; }

    public int LeftOutByLimit { get; set; }

    public int Calls { get; set; }

    public int Named { get; set; }

    public int DiscardedInvalid { get; set; }

    public int OverCandidateLimit { get; set; }

    public int BlockedSubject { get; set; }

    public int BlockedUnclear { get; set; }

    public int BlockedSame { get; set; }

    public int BlockedAgainst { get; set; }

    public int EvidenceGone { get; set; }

    public int Stored { get; set; }

    public int InputTokens { get; set; }

    public int OutputTokens { get; set; }

    public ReadingOutcome Outcome { get; set; }
}
