// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>The texts of a run's system prompt an argument value is looked up in, kept in memory only and as long as the prompt.</summary>
/// <param name="Remembered">Remembered items the owner said or accepted</param>
/// <param name="RememberedPasted">Remembered items that come from pasted text</param>
/// <param name="OwnerDetails">The values of the owner's details</param>
public sealed record ActionPromptTexts(
    IReadOnlyList<string> Remembered, IReadOnlyList<string> RememberedPasted, IReadOnlyList<string> OwnerDetails)
{
    public static ActionPromptTexts None { get; } = new([], [], []);
}
