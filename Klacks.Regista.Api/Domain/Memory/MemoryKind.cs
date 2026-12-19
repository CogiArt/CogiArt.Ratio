// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Memory;

/// <summary>
/// What a memory item or candidate is: a personal preference of the owner, or a rule of how things are always done.
/// </summary>
public enum MemoryKind
{
    Preference = 0,
    Rule = 1,
}
