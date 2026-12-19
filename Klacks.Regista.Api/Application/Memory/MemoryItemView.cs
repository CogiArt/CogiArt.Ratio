// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// An item as the UI shows it: the stored sentence always together with the owner's original sentence, its keywords, origin, state and dates.
/// </summary>
public sealed record MemoryItemView(
    Guid Id, MemoryKind Kind, string Text, string OriginQuote, IReadOnlyList<string> Keywords, MemoryItemOrigin Origin, MemoryItemStatus Status, DateTime CreatedUtc,
    DateTime ChangedUtc, DateTime ReviewUtc)
{
    /// <param name="item">The stored row</param>
    public static MemoryItemView Of(MemoryItem item) =>
        new(item.Id, item.Kind, item.Text, item.OriginQuote, item.Keywords.ToList(), item.Origin, item.Status, item.CreatedUtc, item.ChangedUtc, item.ReviewUtc);
}
