// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The pass input and what the pass checks the output against.
/// </summary>
/// <param name="Text">The message for the pass model</param>
/// <param name="CurrentSpeech">The owner's speech of the newest message, whitespace collapsed (the only quote source)</param>
/// <param name="CurrentPasted">The pasted texts of the newest message by marker number</param>
/// <param name="ActiveItemIds">The ids of the items listed to the pass (the only valid replacements)</param>
/// <param name="ListedKinds">The kind of every listed item by id (a replacement is valid only within the same group of kinds)</param>
public sealed record MemoryPassInput(
    string Text, string CurrentSpeech, IReadOnlyDictionary<int, string> CurrentPasted, IReadOnlySet<Guid> ActiveItemIds,
    IReadOnlyDictionary<Guid, MemoryKind> ListedKinds)
{
    public bool HasSpeech => CurrentSpeech.Length > 0;
}
