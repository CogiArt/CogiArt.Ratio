// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// One part of the owner's message, in the order the owner wrote it.
/// </summary>
/// <param name="Kind">Speech, pasted text, or (server-only, old request shape) unclassified</param>
/// <param name="Text">The text exactly as it came in</param>
public sealed record MessageSegment(MessageSegmentKind Kind, string Text);
