// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// One proposed item that waits for the owner's answer, or was answered (table <c>memory_candidates</c>): the text it would
/// store (English; a fact about the owner in the owner's language), the owner's original sentence, the conversation it came from, the conversation it was offered in (at most two proposals
/// per conversation), the item it would replace, its keywords, its dates, whether it is a fact about the owner (and which field of "About me" it says), the state of its conversation when it was handed out, and whether its sentence was only heard (the owner never saw it: it may be another person). Rejected rows stay: they are the list of what is never proposed again.
/// </summary>
public sealed class MemoryCandidate
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public MemoryKind Kind { get; set; }

    public string ProposedText { get; set; } = string.Empty;

    public string OriginQuote { get; set; } = string.Empty;

    public MemoryCandidateOrigin Origin { get; set; }

    public Guid ConversationId { get; set; }

    public MemoryCandidateStatus Status { get; set; }

    public Guid? ReplacesItemId { get; set; }

    public Guid? OfferedInConversation { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? DecidedUtc { get; set; }

    public DateTime ExpiresUtc { get; set; }

    public List<string> Keywords { get; set; } = [];

    public bool IsOwnerFact { get; set; }

    public AboutOwnerField? AboutField { get; set; }

    public MemoryDose? Dose { get; set; }

    public bool Heard { get; set; }
}
