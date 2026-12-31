// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Sends every active project and decision with a run while the owner has at most <see cref="MemoryLimits.SendAllMaxItems"/> active
/// entries and all of them together fit <see cref="MemoryLimits.SendAllMaxChars"/>. A project or decision of pasted origin is never
/// sent this way: it keeps coming only when the owner names one of its keywords.
/// </summary>
public static class MemorySendAll
{
    /// <param name="items">All active items of the owner</param>
    /// <param name="named">The items the owner's words name by keyword</param>
    /// <param name="otherChars">The characters the other memory blocks of the prompt take</param>
    /// <param name="zone">The zone the source dates are read in</param>
    /// <returns>The block with the named items first, or null when the limits do not allow sending all</returns>
    public static MemorySelectedBlockResult? Build(IReadOnlyList<MemoryItem> items, IReadOnlyList<MemorySelectionMatch> named, int otherChars, TimeZoneInfo zone)
    {
        if (items.Count > MemoryLimits.SendAllMaxItems)
        {
            return null;
        }

        var namedIds = named.Select(match => match.Item.Id).ToHashSet();
        var matches = named.Concat(items
                .Where(item => MemoryKinds.IsAnchored(item.Kind) && !MemoryOrigins.IsPasted(item.Origin) && !namedIds.Contains(item.Id))
                .OrderByDescending(item => item.ChangedUtc)
                .Select(item => new MemorySelectionMatch(item, false, 0, [])))
            .ToList();
        var block = MemorySelectedBlock.Build(matches, int.MaxValue, zone);
        return otherChars + block.Text.Length > MemoryLimits.SendAllMaxChars ? null : block;
    }
}
