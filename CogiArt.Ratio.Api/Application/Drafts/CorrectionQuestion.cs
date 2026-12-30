// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>
/// The question under a run that changed a draft: does this hold from now on? Held in memory only; without an answer nothing is stored.
/// </summary>
/// <param name="Words">What the owner typed or dictated in the message that led to the change, cut to the length of a rule</param>
/// <param name="Template">The kind of text the draft is, or null</param>
public sealed record CorrectionQuestion(string Words, DraftTemplateKind? Template);
