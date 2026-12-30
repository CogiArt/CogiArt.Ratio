// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Promises;

/// <summary>
/// One line the reading for promises found (table <c>promises</c>). Open while <see cref="End"/> is null. It rests on its run and falls
/// with it, unless the owner kept it. A line ended as done or not needed keeps its text until the daily tidy, one ended as no promise
/// loses it at once.
/// </summary>
public sealed class Promise
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public string? Matter { get; set; }

    public DateOnly? DueOn { get; set; }

    public Guid? RunId { get; set; }

    /// <summary>Where the owner's words stand in the message of the run; the words themselves are not stored.</summary>
    public int? QuoteStart { get; set; }

    public int? QuoteLength { get; set; }

    public DateTime SaidUtc { get; set; }

    public DateTime FoundUtc { get; set; }

    public DateTime? KeptUtc { get; set; }

    public PromiseEnd? End { get; set; }

    public DateTime? EndedUtc { get; set; }

    /// <summary>When Ratio asked whether to help with this line; a line is asked about once.</summary>
    public DateTime? OfferedUtc { get; set; }

    public PromiseOfferAnswer? OfferAnswer { get; set; }

    public DateTime? OfferAnsweredUtc { get; set; }
}
