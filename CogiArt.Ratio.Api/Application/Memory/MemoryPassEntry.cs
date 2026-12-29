// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// One entry of the pass output, after the strict parse.
/// </summary>
/// <param name="Kind">One-off, preference, rule, project or decision</param>
/// <param name="Text">The sentence to store: a fact about the owner in the owner's language, every other entry in
/// English (empty for a one-off or a pasted marker)</param>
/// <param name="Quote">The owner's words it comes from, verbatim and untranslated</param>
/// <param name="ReplacesItemId">The active item it contradicts, or null</param>
/// <param name="Command">True when the owner explicitly asked to remember it</param>
/// <param name="PastedMarker">The number of the pasted text the command points at, or null</param>
/// <param name="AboutOwner">True for a fact about the owner: always only a proposal</param>
/// <param name="AboutField">The field of "About me" the fact says, or null</param>
/// <param name="Keywords">The keywords as the model wrote them (not yet cleaned); empty for every kind but project and decision</param>
public sealed record MemoryPassEntry(
    MemoryPassKind Kind, string Text, string Quote, Guid? ReplacesItemId, bool Command, int? PastedMarker, IReadOnlyList<string> Keywords,
    bool AboutOwner = false, AboutOwnerField? AboutField = null);
