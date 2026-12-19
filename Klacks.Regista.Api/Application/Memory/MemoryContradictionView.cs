// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// A hint under a run: the item the owner's command stored may contradict an item that stays active (only the owner withdraws it).
/// </summary>
/// <param name="StoredItemId">The item the command stored</param>
/// <param name="OldItemId">The active item the model named</param>
/// <param name="OldText">The text of that item (English, as the owner sees it on the Memory page)</param>
public sealed record MemoryContradictionView(Guid StoredItemId, Guid OldItemId, string OldText);
