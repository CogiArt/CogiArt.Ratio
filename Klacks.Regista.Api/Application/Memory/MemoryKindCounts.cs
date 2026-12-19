// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The measure of the memory page for one kind, counted like <see cref="MemoryCounts"/> over proposals only and by the kind the pass proposed (a card the owner kept under another kind still counts under the proposed one, because the share measures the pass).
/// </summary>
/// <param name="Kind">The kind the pass proposed</param>
/// <param name="Proposed">How many proposals of this kind were made</param>
/// <param name="Kept">How many were kept (accepted or changed)</param>
/// <param name="Rejected">How many were rejected</param>
/// <param name="Expired">How many expired</param>
public sealed record MemoryKindCounts(MemoryKind Kind, int Proposed, int Kept, int Rejected, int Expired);
