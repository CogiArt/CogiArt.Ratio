// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Drafts;

/// <summary>
/// One step of a run on an order of Dictor (table <c>dictor_draft_steps</c>), without any content: which run, which order, what it came
/// to, when the owner was asked whether the change holds from now on, and whether a rule came of it. It goes with its run.
/// </summary>
public sealed class DraftStep
{
    public Guid RunId { get; set; }

    public Guid OrderId { get; set; }

    public int OwnerId { get; set; }

    public Guid ConversationId { get; set; }

    public DraftStepKind Kind { get; set; }

    public DateTime AtUtc { get; set; }

    public DateTime? AskedUtc { get; set; }

    public bool MadeRule { get; set; }
}
