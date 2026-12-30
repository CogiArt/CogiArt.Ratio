// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's request: either the ordered segments (speech, pasted or heard) or the old single message (the shape before segments; it reaches
/// the model as before and never becomes memory), never both; and, to continue a conversation, the run it follows.
/// </summary>
public sealed record RunInput(string? Message, IReadOnlyList<RunSegmentInput>? Segments, Guid? ContinueRunId);
