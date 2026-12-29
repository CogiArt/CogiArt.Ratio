// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The conversations the owner can open, how many days after its last message a conversation is deleted, and how many days an entry of
/// the content-free record of actions stays.
/// </summary>
public sealed record ConversationList(IReadOnlyList<ConversationOverview> Conversations, int? KeptDays, int RecordDays);
