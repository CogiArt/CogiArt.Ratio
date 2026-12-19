// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The answer to an activation: its outcome and, when done, the stored item.
/// </summary>
public sealed record MemoryActivationResult(MemoryOutcome Outcome, MemoryItem? Item);
