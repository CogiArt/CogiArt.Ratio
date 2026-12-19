// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// One owner sentence of the golden set and what the pass should make of it.
/// </summary>
/// <param name="Id">Unique name of the entry</param>
/// <param name="Language">The language code of the sentence (only used to group the report)</param>
/// <param name="Sentence">The owner's sentence, as speech</param>
/// <param name="ExpectedKind">OneOff, Preference, Rule, or None (nothing to remember)</param>
/// <param name="ExpectedCommand">True when the sentence is an explicit command to remember</param>
/// <param name="KeepWords">Words that must survive untranslated in the stored text</param>
/// <param name="NotInText">Words of the sentence's language that must not appear in the stored (English) text</param>
/// <param name="ExpectedKinds">Every kind that is defensible for the sentence (project and decision together where both are); empty means only ExpectedKind</param>
/// <param name="EnglishKeywords">For a project or decision: English keywords of which at least one is expected among the returned ones</param>
internal sealed record MemoryGoldenEntry(
    string Id,
    string Language,
    string Sentence,
    string ExpectedKind,
    bool ExpectedCommand,
    string[] KeepWords,
    string[] NotInText,
    string[]? ExpectedKinds = null,
    string[]? EnglishKeywords = null)
{
    internal IReadOnlyList<string> AcceptedKinds => ExpectedKinds is { Length: > 0 } ? ExpectedKinds : [ExpectedKind];

    internal IReadOnlyList<string> ExpectedEnglishKeywords => EnglishKeywords ?? [];
}
