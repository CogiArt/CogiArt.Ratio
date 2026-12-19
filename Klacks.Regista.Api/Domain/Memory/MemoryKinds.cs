// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// The two groups of memory kinds: always on (preference, rule: in every run's prompt) and anchored (project, decision: in a run's
/// prompt only when the owner's speech names one of the item's keywords).
/// </summary>
public static class MemoryKinds
{
    /// <param name="kind">The kind of an item or candidate</param>
    public static bool IsAnchored(MemoryKind kind) => kind is MemoryKind.Project or MemoryKind.Decision;
}
