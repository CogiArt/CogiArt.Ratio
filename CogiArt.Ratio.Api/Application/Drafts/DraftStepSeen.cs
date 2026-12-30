// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>What a run saw of one order while it worked.</summary>
/// <param name="OrderId">The order in Dictor</param>
/// <param name="Revision">True when the call was the one that changes an order, false for a new order</param>
/// <param name="Ready">True when a draft came back, false when Dictor asked back</param>
/// <param name="Template">The kind of text, when Dictor named one of the known ones</param>
public sealed record DraftStepSeen(Guid OrderId, bool Revision, bool Ready, DraftTemplateKind? Template);
