// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The conversations the owner can open, and after how many minutes without use a conversation is gone (they live in memory only, a
/// restart loses them).
/// </summary>
public sealed record ConversationList(IReadOnlyList<ConversationOverview> Conversations, int KeptMinutes);
