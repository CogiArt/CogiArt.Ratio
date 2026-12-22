// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The body of the close of the current conversation.
/// </summary>
/// <param name="RunIds">The runs the owner saw when starting a new conversation</param>
public sealed record CloseConversationInput(IReadOnlyList<Guid>? RunIds);
