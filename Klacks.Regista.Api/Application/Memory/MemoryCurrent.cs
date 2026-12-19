// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// What the store holds now about the candidates and items a run's memory part names: the candidates that still wait for the owner and
/// the items that are still active (their current rows). Everything not listed was decided, expired, withdrawn or deleted since.
/// </summary>
/// <param name="WaitingCandidateIds">The named candidates that still wait</param>
/// <param name="ActiveItems">The named items that are still active, as stored now</param>
public sealed record MemoryCurrent(IReadOnlyCollection<Guid> WaitingCandidateIds, IReadOnlyList<MemoryItem> ActiveItems);
