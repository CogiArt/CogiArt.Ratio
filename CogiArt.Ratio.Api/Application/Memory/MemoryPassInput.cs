// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The pass input and what the pass checks the output against.
/// </summary>
/// <param name="Text">The message for the pass model</param>
/// <param name="CurrentSpeech">The owner's speech and heard text of the newest message, whitespace collapsed (the only quote source)</param>
/// <param name="CurrentPasted">The pasted texts of the newest message by marker number</param>
/// <param name="ActiveItemIds">The ids of the items listed to the pass (the only valid replacements)</param>
/// <param name="ListedKinds">The kind of every listed item by id (a replacement is valid only within the same group of kinds)</param>
/// <param name="CurrentTyped">The newest message's typed or dictated speech, whitespace collapsed: one entry per segment when it also holds heard text</param>
/// <param name="HasHeard">A message of the conversation, newest or earlier, holds heard text: the pass only proposes</param>
public sealed record MemoryPassInput(
    string Text, string CurrentSpeech, IReadOnlyDictionary<int, string> CurrentPasted, IReadOnlySet<Guid> ActiveItemIds,
    IReadOnlyDictionary<Guid, MemoryKind> ListedKinds, IReadOnlyList<string> CurrentTyped, bool HasHeard)
{
    public bool HasSpeech => CurrentSpeech.Length > 0;
}
