// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The content-free flag of Night decision 23: whether pasted or unclassified text of the newest message contains a keyword of an active
/// anchored item that was not selected. It only returns a flag and names no item and no keyword, so foreign text selects and reveals nothing.
/// </summary>
public static class MemoryPastedHint
{
    /// <param name="activeItems">The owner's active items (only anchored ones count)</param>
    /// <param name="newestMessage">The segments of the owner's newest message</param>
    /// <param name="selectedIds">The ids of the items the selection chose</param>
    public static bool AnySkipped(IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<MessageSegment> newestMessage, IReadOnlySet<Guid> selectedIds)
    {
        var foreign = newestMessage
            .Where(segment => segment.Kind is MessageSegmentKind.Pasted or MessageSegmentKind.Unclassified && !segment.Heard)
            .Select(segment => MemoryKeywordMatch.Tokens(segment.Text))
            .ToList();
        if (foreign.Count == 0)
        {
            return false;
        }

        return activeItems
            .Where(item => MemoryKinds.IsAnchored(item.Kind) && !selectedIds.Contains(item.Id))
            .SelectMany(item => item.Keywords)
            .Select(MemoryKeywordMatch.Tokens)
            .Any(keyword => foreign.Any(segment => MemoryKeywordMatch.Matches(keyword, segment)));
    }
}
