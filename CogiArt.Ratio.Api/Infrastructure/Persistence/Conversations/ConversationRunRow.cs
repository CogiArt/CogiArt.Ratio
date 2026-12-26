// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;

/// <summary>One run of a stored conversation; <see cref="Data"/> is its record as JSON.</summary>
public sealed class ConversationRunRow
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public Guid ConversationId { get; set; }

    public long Sequence { get; set; }

    public DateTime LastMessageUtc { get; set; }

    public bool Closed { get; set; }

    public string Data { get; set; } = string.Empty;
}
