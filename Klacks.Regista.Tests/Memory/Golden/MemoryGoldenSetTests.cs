// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory.Golden;

/// <summary>
/// The golden set file is well formed (always runs, no model): unique ids, a language code and a sentence per entry, a known expected
/// kind, keep-words that stand in their sentence, every language with each kind (project and decision included), a command, an anchored command and a look-alike, English keywords for
/// every anchored entry, retrieval cases that name an anchored entry and cross languages, and cross-language cases whose marker stands in the item. The checks group by the language field only, so a new language needs JSON entries only.
/// </summary>
[TestFixture]
public class MemoryGoldenSetTests
{
    private static readonly string[] ExpectedKinds =
    [
        nameof(MemoryPassKind.OneOff), nameof(MemoryPassKind.Preference), nameof(MemoryPassKind.Rule),
        nameof(MemoryPassKind.Project), nameof(MemoryPassKind.Decision), MemoryGoldenSetFile.NoEntry,
    ];

    private const int MinimumCrossings = 5;

    private static readonly string[] AnchoredKinds = [nameof(MemoryPassKind.Project), nameof(MemoryPassKind.Decision)];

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
            (!entry.ExpectedCommand || entry.ExpectedKind != MemoryGoldenSetFile.NoEntry && entry.ExpectedKind != nameof(MemoryPassKind.OneOff))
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
            language.ShouldContain(entry => entry.ExpectedCommand && AnchoredKinds.Contains(entry.ExpectedKind), language.Key);
        }
    }

    [Test]
    public void Every_cross_language_case_carries_its_marker_in_the_item()
    {
        var cases = MemoryGoldenSetFile.Load().CrossLanguage;

        cases.ShouldNotBeEmpty();
        cases.ShouldAllBe(entry => entry.ItemText.Contains(entry.MustContain, StringComparison.Ordinal) && entry.RunMessage.Length > 0);
    }

    [Test]
    public void Every_anchored_entry_has_english_keywords_and_every_accepted_kind_is_known()
    {
        foreach (var entry in MemoryGoldenSetFile.Load().Entries)
        {
            entry.AcceptedKinds.ShouldContain(entry.ExpectedKind, entry.Id);
            entry.AcceptedKinds.ShouldAllBe(kind => ExpectedKinds.Contains(kind), entry.Id);
            if (AnchoredKinds.Contains(entry.ExpectedKind))
            {
                entry.ExpectedEnglishKeywords.ShouldNotBeEmpty(entry.Id);
                entry.ExpectedEnglishKeywords.ShouldAllBe(keyword => !string.IsNullOrWhiteSpace(keyword), entry.Id);
            }
        }
    }

    [Test]
    public void Every_retrieval_case_names_an_anchored_entry_and_the_cases_cross_languages()
    {
        var set = MemoryGoldenSetFile.Load();
        var anchored = set.Entries.Where(entry => AnchoredKinds.Contains(entry.ExpectedKind)).ToDictionary(entry => entry.Id);

        set.Retrieval.ShouldNotBeEmpty();
        set.Retrieval.Select(entry => entry.Id).ShouldBeUnique();
        foreach (var retrieval in set.Retrieval)
        {
            anchored.ShouldContainKey(retrieval.EntryId, retrieval.Id);
            retrieval.QuestionLanguage.ShouldNotBeNullOrWhiteSpace(retrieval.Id);
            retrieval.Question.ShouldNotBeNullOrWhiteSpace(retrieval.Id);
        }

        var crossings = set.Retrieval.Count(entry => entry.QuestionLanguage != anchored[entry.EntryId].Language);
        crossings.ShouldBeGreaterThanOrEqualTo(MinimumCrossings);
        set.Retrieval.ShouldContain(entry => entry.QuestionLanguage == anchored[entry.EntryId].Language && entry.ExpectSelected);
        set.Retrieval.ShouldContain(entry => !entry.ExpectSelected);
    }
}
