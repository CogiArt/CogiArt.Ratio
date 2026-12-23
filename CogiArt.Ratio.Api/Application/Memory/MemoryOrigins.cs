// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Which origins of an item count as pasted: every one that is not a known origin of the owner's own words.
/// </summary>
public static class MemoryOrigins
{
    /// <param name="origin">The item's origin</param>
    public static bool IsPasted(MemoryItemOrigin origin) => origin is not (MemoryItemOrigin.Proposed or MemoryItemOrigin.OwnerCommand);
}
