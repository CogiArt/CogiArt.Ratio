// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>
/// The run a guess rests on (table <c>memory_guess_evidence</c>): ids only. The database deletes it with its run, in the same
/// statement, and then the waiting long-turn guess that has no evidence left.
/// </summary>
public sealed class MemoryGuessEvidence
{
    public Guid GuessId { get; set; }

    public Guid RunId { get; set; }

    public Guid ConversationId { get; set; }
}
