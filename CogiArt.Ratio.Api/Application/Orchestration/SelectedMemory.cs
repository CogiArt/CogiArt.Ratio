// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What the run takes from the owner's memory at its start: the texts of the always-on block, the ready selected block, the items the
/// run view names, the two flags of the selection and whether an item of pasted origin is among
/// them. <see cref="Unavailable"/> is the part of a run whose memory could not be read or
/// selected: no block, no items (the view then says so).
/// </summary>
/// <param name="AlwaysOnTexts">The texts of the preference and rule items for the first block</param>
/// <param name="SelectedBlock">The ready second block (empty without a selection)</param>
/// <param name="ActiveItems">The always-on items and the selected ones, or null when the memory was not available</param>
/// <param name="SelectionCapped">More project or decision items matched than fit</param>
/// <param name="PastedKeywordsSkipped">Pasted text named a keyword of an item that was not selected</param>
/// <param name="FactsBlock">The ready block of the confirmed facts about the owner (empty without one)</param>
/// <param name="SentAlong">Items that are in the prompt only because they are sent with every run or offered by meaning: that is no use of them</param>
/// <param name="IncludesPastedItem">An item remembered from pasted text is in the prompt, so the answer is not the owner's words alone</param>
/// <param name="SearchSentenceUsed">A search sentence of the model brought the hits of the second meaning search</param>
/// <param name="ActionTexts">The texts of the items in the prompt, pasted origin apart, for the record of actions</param>
internal sealed record SelectedMemory(
    IReadOnlyList<string> AlwaysOnTexts, string SelectedBlock, IReadOnlyList<ActiveItemView>? ActiveItems, bool SelectionCapped, bool PastedKeywordsSkipped, bool IncludesPastedItem, string FactsBlock = "",
    IReadOnlyList<Guid>? SentAlong = null, ActionPromptTexts? ActionTexts = null, bool SearchSentenceUsed = false)
{
    public static SelectedMemory Unavailable { get; } = new([], string.Empty, null, false, false, false);
}
