// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Promises;

/// <summary>The reading mark of one message (table <c>promise_messages</c>): how often it was tried and whether it was read.</summary>
public sealed class PromiseMessage
{
    public Guid RunId { get; set; }

    public int OwnerId { get; set; }

    public int Tries { get; set; }

    public DateTime LastTriedUtc { get; set; }

    public bool Read { get; set; }
}
