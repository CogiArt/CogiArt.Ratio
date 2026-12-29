// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>
/// The owner's consent to the weekly reading for long turns, and to nothing else: a later kind of reading needs a switch of its own, off by default. It is the switch (table <c>memory_long_turn_switches</c>): on since <see cref="LongTurnsSinceUtc"/>, off when it is
/// null or there is no row. <see cref="ReleasedUtc"/> holds when guesses were shown in the last days, so answering one does not let
/// the next one through early.
/// </summary>
public sealed class MemoryLongTurnSwitch
{
    public int OwnerId { get; set; }

    public DateTime? LongTurnsSinceUtc { get; set; }

    /// <summary>The creation time of the owner row that gave the consent; with another or no owner row the switch is off.</summary>
    public DateTime? OwnerCreatedUtc { get; set; }

    public List<DateTime> ReleasedUtc { get; set; } = [];
}
