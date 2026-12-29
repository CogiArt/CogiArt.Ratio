// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// One confirmed preference, rule, project or decision of an owner (table <c>memory_items</c>): the sentence that enters the system prompt (English; a fact about the owner in the owner's language), the
/// owner's original sentence it rests on, where it came from, whether it applies, the item that took its place, its keywords, its dates, its use in prompts, and whether it is a fact about the owner (and which field of "About me" it says).
/// </summary>
public sealed class MemoryItem
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public MemoryKind Kind { get; set; }

    public string Text { get; set; } = string.Empty;

    public string OriginQuote { get; set; } = string.Empty;

    public MemoryItemOrigin Origin { get; set; }

    public MemoryItemStatus Status { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime ChangedUtc { get; set; }

    public DateTime ReviewUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public int UseCount { get; set; }

    public Guid? CandidateId { get; set; }

    public Guid? SupersededById { get; set; }

    public List<string> Keywords { get; set; } = [];

    public bool IsOwnerFact { get; set; }

    public AboutOwnerField? AboutField { get; set; }
}
