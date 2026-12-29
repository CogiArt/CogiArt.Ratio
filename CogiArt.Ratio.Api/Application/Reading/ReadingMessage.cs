// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>One usable message of the owner as the reading sends it, with the run it came from.</summary>
/// <param name="RunId">The run of the message</param>
/// <param name="ConversationId">Its conversation</param>
/// <param name="SentUtc">When the run started</param>
/// <param name="Text">The owner's speech on one line</param>
public sealed record ReadingMessage(Guid RunId, Guid ConversationId, DateTime SentUtc, string Text);
