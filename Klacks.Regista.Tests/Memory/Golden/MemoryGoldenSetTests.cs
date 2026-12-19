// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// The golden set file is well formed (always runs, no model): unique ids, a language code and a sentence per entry, a known expected
/// kind, keep-words that stand in their sentence, every language with each kind, a command and a look-alike, and cross-language cases
/// whose marker stands in the item. The checks group by the language field only, so a new language needs JSON entries only.
/// </summary>
[TestFixture]
public class MemoryGoldenSetTests
{
    private static readonly string[] ExpectedKinds =
        [nameof(MemoryPassKind.OneOff), nameof(MemoryPassKind.Preference), nameof(MemoryPassKind.Rule), MemoryGoldenSetFile.NoEntry];

    [Test]
    public void Every_entry_is_complete_and_its_keep_words_stand_in_its_sentence()
    {
        var set = MemoryGoldenSetFile.Load();

        set.Entries.ShouldNotBeEmpty();
        set.Entries.Select(entry => entry.Id).ShouldBeUnique();
        foreach (var entry in set.Entries)
        {
            entry.Language.ShouldNotBeNullOrWhiteSpace(entry.Id);
            entry.Sentence.ShouldNotBeNullOrWhiteSpace(entry.Id);
            ExpectedKinds.ShouldContain(entry.ExpectedKind, entry.Id);
            entry.KeepWords.ShouldAllBe(word => entry.Sentence.Contains(word, StringComparison.Ordinal), entry.Id);
            (!entry.ExpectedCommand || entry.ExpectedKind == nameof(MemoryPassKind.Preference) || entry.ExpectedKind == nameof(MemoryPassKind.Rule))
                .ShouldBeTrue(entry.Id);
        }
    }

    [Test]
    public void Every_language_has_each_kind_a_command_and_a_look_alike()
    {
        foreach (var language in MemoryGoldenSetFile.Load().Entries.GroupBy(entry => entry.Language))
        {
            language.Select(entry => entry.ExpectedKind).Distinct().ShouldBe(ExpectedKinds, ignoreOrder: true, language.Key);
            language.ShouldContain(entry => entry.ExpectedCommand, language.Key);
        }
    }

    [Test]
    public void Every_cross_language_case_carries_its_marker_in_the_item()
    {
        var cases = MemoryGoldenSetFile.Load().CrossLanguage;

        cases.ShouldNotBeEmpty();
        cases.ShouldAllBe(entry => entry.ItemText.Contains(entry.MustContain, StringComparison.Ordinal) && entry.RunMessage.Length > 0);
    }
}
