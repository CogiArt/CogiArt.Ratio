// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>Active items in memory, for the conditions of the search sentence.</summary>
internal static class SentenceItems
{
    internal static IReadOnlyList<MemoryItem> Of(int projects, int rules = 0, int pasted = 0) =>
    [
        .. Enumerable.Range(0, projects).Select(_ => Item(MemoryKind.Project, MemoryItemOrigin.OwnerCommand)),
        .. Enumerable.Range(0, rules).Select(_ => Item(MemoryKind.Rule, MemoryItemOrigin.OwnerCommand)),
        .. Enumerable.Range(0, pasted).Select(_ => Item(MemoryKind.Project, MemoryItemOrigin.PastedByCommand)),
    ];

    private static MemoryItem Item(MemoryKind kind, MemoryItemOrigin origin) => new()
    {
        Id = Guid.NewGuid(), OwnerId = 1, Kind = kind, Text = "item", OriginQuote = "item", Origin = origin, Status = MemoryItemStatus.Active,
    };
}
