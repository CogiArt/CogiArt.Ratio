// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What a <c>create_draft</c> answer came to.
/// </summary>
/// <param name="Kind">A draft or a question back</param>
/// <param name="OrderId">The order id in canonical form</param>
public sealed record DictorDraftResult(DraftNoteKind Kind, string OrderId);
