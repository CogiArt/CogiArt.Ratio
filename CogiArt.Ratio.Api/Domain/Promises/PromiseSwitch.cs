// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Promises;

/// <summary>
/// The owner's consent to the daily reading for promises and to nothing else (table <c>promise_switches</c>): on since
/// <see cref="SinceUtc"/>, off when it is null or there is no row. It also holds when the counter stopped the reading, since when the
/// counter counts and the numbers of the last round.
/// </summary>
public sealed class PromiseSwitch
{
    public int OwnerId { get; set; }

    public DateTime? SinceUtc { get; set; }

    /// <summary>The creation time of the owner row that gave the consent; with another or no owner row the switch is off.</summary>
    public DateTime? OwnerCreatedUtc { get; set; }

    public DateTime? StoppedByCounterUtc { get; set; }

    public DateTime? CounterSinceUtc { get; set; }

    public DateTime? LastRoundUtc { get; set; }

    /// <summary>Since when the offers of help are on; only while the reading is on.</summary>
    public DateTime? OfferSinceUtc { get; set; }

    public DateTime? OfferStoppedByCounterUtc { get; set; }

    public DateTime? OfferCounterSinceUtc { get; set; }

    /// <summary>When the last offer was made; it stays when its line is gone, so no second one follows that day.</summary>
    public DateTime? LastOfferUtc { get; set; }

    public Guid? LastOfferPromiseId { get; set; }

    /// <summary>Runs started with help after a yes to the offer.</summary>
    public int HelpedByOffer { get; set; }

    /// <summary>Runs started with help from the button of a line.</summary>
    public int HelpedByButton { get; set; }

    /// <summary>Lines of the last round that were named and not kept.</summary>
    public int LastNotKept { get; set; }

    /// <summary>Messages of the last round for which the model gave no usable answer, each counted once.</summary>
    public int LastUnanswered { get; set; }

    /// <summary>Messages the last round left for a later day.</summary>
    public int LastLeft { get; set; }
}
