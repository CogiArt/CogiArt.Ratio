// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// One attempt of a tool call without its content. The only strings are the tool's name from the accepted catalogue and the name of
/// the library's outcome, both capped.
/// </summary>
public sealed record ActionCall
{
    public Guid Id { get; set; }

    public Guid RunId { get; set; }

    public int OwnerId { get; set; }

    public int Ordinal { get; set; }

    public DateTime CalledUtc { get; set; }

    public Guid? ConnectionId { get; set; }

    public ActionKnownApp? KnownApp { get; set; }

    public string? Tool { get; set; }

    public bool Reads { get; set; }

    public ActionCallOutcome Outcome { get; set; }

    public ActionNotRunReason? NotRunReason { get; set; }

    public string? LibraryOutcome { get; set; }

    public bool HistoryCut { get; set; }

    public bool Withheld { get; set; }

    public ActionOwnerAct OwnerAct { get; set; }

    public ActionConfirmReason? ConfirmReason { get; set; }

    public bool PastedBefore { get; set; }

    public bool RememberedPastedBefore { get; set; }

    public bool ResultsBefore { get; set; }

    public bool BroughtContent { get; set; }

    public int UnknownArguments { get; set; }
}
