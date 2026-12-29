// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.OpenItems;

/// <summary>
/// One followed line of the list "Still open". It holds no text of the other app: only which entry it is, its times and how it ended.
/// </summary>
public sealed class OpenItem
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public OpenItemSource Source { get; set; }

    /// <summary>The id of the order in Dictor or of the note in Auditus.</summary>
    public Guid ExternalId { get; set; }

    /// <summary>When the order was created or the message was received.</summary>
    public DateTime CreatedUtc { get; set; }

    public DateOnly? DueOn { get; set; }

    /// <summary>When the app last said that the entry is open.</summary>
    public DateTime LastOpenUtc { get; set; }

    /// <summary>From when the line is no longer followed if nobody touches it.</summary>
    public DateTime ExpiresUtc { get; set; }

    public OpenItemEnd? End { get; set; }

    public DateTime? EndedUtc { get; set; }
}
