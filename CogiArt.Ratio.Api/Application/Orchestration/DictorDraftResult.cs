// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Drafts;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What a <c>create_draft</c> answer came to.
/// </summary>
/// <param name="Kind">A draft or a question back</param>
/// <param name="OrderId">The order id in canonical form</param>
/// <param name="Template">The kind of text of the draft, when it is one of the known ones</param>
public sealed record DictorDraftResult(DraftNoteKind Kind, string OrderId, DraftTemplateKind? Template = null);
