// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// One message of the conversation as the UI shows it: the owner's request (its segments, so pasted text can be shown marked; the text
/// is the segment texts joined by a blank line) or the assistant's text (no segments; never a tool result).
/// </summary>
public sealed record RunMessageView(RunMessageRole Role, string Text, IReadOnlyList<MessageSegment> Segments);
