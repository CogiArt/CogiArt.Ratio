// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The measure of the memory page, over proposals only (the cards of pasted commands and the proposals an explicit command accepted count nowhere): how many were proposed, kept
/// (accepted or changed), rejected and expired.
/// </summary>
public sealed record MemoryCounts(int Proposed, int Kept, int Rejected, int Expired);
