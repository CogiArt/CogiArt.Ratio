// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// An item as the UI shows it: the stored sentence always together with the owner's original sentence, its keywords, origin, state and dates. A replaced
/// item also names the one that took its place, with its text while that one is still stored.
/// </summary>
public sealed record MemoryItemView(
    Guid Id, MemoryKind Kind, string Text, string OriginQuote, IReadOnlyList<string> Keywords, MemoryItemOrigin Origin, MemoryItemStatus Status, DateTime CreatedUtc,
    DateTime ChangedUtc, DateTime ReviewUtc, Guid? SupersededById, string? SupersededByText, bool IsFact = false)
{
    /// <param name="item">The stored row</param>
    /// <param name="supersededByText">The text of the item that took its place, or null</param>
    public static MemoryItemView Of(MemoryItem item, string? supersededByText = null) =>
        new(item.Id, item.Kind, item.Text, item.OriginQuote, item.Keywords.ToList(), item.Origin, item.Status, item.CreatedUtc, item.ChangedUtc, item.ReviewUtc,
            item.SupersededById, supersededByText, item.IsOwnerFact);
}
