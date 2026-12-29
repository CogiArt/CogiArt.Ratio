// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Reading;

/// <summary>
/// Something the weekly reading supposes (table <c>memory_guesses</c>): a matter and its turn, without any effect. It holds no copy of
/// a message. Only the owner's yes makes an item of it (and removes the guess); a declined one stays for a time without evidence.
/// </summary>
public sealed class MemoryGuess
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public GuessKind Kind { get; set; }

    public string Matter { get; set; } = string.Empty;

    public GuessTurn Turn { get; set; }

    public GuessState State { get; set; }

    public DateTime FoundUtc { get; set; }

    /// <summary>When it was shown to the owner, or null while it waits for its turn.</summary>
    public DateTime? ShownUtc { get; set; }

    public DateTime? DeclinedUtc { get; set; }
}
