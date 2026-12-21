// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Memory;

/// <summary>
/// Whether an item applies in every run, or was withdrawn by the owner (the row stays for the origin trail).
/// </summary>
public enum MemoryItemStatus
{
    Withdrawn = 0,
    Active = 1,
}
