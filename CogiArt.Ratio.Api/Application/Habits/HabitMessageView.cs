// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>One of the owner's messages a shown habit rests on, read live from its conversation.</summary>
public sealed record HabitMessageView(string Text, DateTime SentUtc, Guid ConversationId, Guid RunId);
