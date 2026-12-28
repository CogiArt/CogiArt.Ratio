// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The pre-fill for «About me»: taken from the owner's own words alone, by code; unclear stays empty. All names and places are invented.
/// </summary>
[TestFixture]
public class AboutMePrefillReaderTests
{
    private const string NameQuestion = "Wie heisst du mit Vor- und Nachnamen, und wie soll ich dich nennen?";
    private const string GenderQuestion = "Wie soll ich in Texten über dich schreiben: männlich, weiblich oder neutral?";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";

    [Test]
    public void Free_sentences_without_a_question_or_an_assignment_fill_nothing()
    {
        Read(Owner("Ich heisse Mira, wohne in Beispielwil und bin eine Frau. Du ist recht.")).ShouldBe(AboutMePrefill.Empty);
    }

    [TestCase("Ich bin Mira", "Mira")]
    [TestCase("Nenn mich Mimi", "Mimi")]
    [TestCase("Ja gern, Mira", "Mira")]
    [TestCase("Mira Muster, genannt Mimi", "Mimi")]
    [TestCase("Mira Muster", null)]
    [TestCase("weiter", null)]
    [TestCase("Nein, lieber nicht", null)]
    public void A_short_answer_to_the_name_question_names_the_call_name_only_when_clear(string answer, string? expected)
    {
        Read(Assistant(NameQuestion), Owner(answer)).CallName.ShouldBe(expected);
    }

    [Test]
    public void A_town_with_an_abbreviated_saint_stays_whole()
    {
        Read(Assistant(TownQuestion), Owner("1234 St. Beispiel")).HomeTown.ShouldBe("St. Beispiel");
    }

    [TestCase("männlich", "male")]
    [TestCase("Weiblich bitte", "female")]
    [TestCase("divers", "diverse")]
    [TestCase("neutral", null)]
    [TestCase("männlich oder weiblich, egal", null)]
    public void The_gender_takes_only_an_explicit_word(string answer, string? expected)
    {
        Read(Assistant(GenderQuestion), Owner(answer)).Gender.ShouldBe(expected);
    }

    [TestCase("Beispielwil", null, "Beispielwil", null)]
    [TestCase("1234 Beispielwil, Schweiz", "1234", "Beispielwil", "Schweiz")]
    [TestCase("In Bad Muster in Deutschland", null, "Bad Muster", "Deutschland")]
    [TestCase("PLZ 1234, Beispielwil", "1234", "Beispielwil", null)]
    [TestCase("in der Schweiz", null, null, "Schweiz")]
    [TestCase("Beispielwil, Musterdorf", null, null, null)]
    [TestCase("Nicht in Beispielwil", null, null, null)]
    [TestCase("Das sag ich dir später", null, null, null)]
    public void A_short_answer_to_the_town_question_gives_town_country_and_postal_code(string answer, string? postalCode, string? town, string? country)
    {
        var prefill = Read(Assistant(TownQuestion), Owner(answer));

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((postalCode, town, country));
    }

    [TestCase("Du ist recht", "informal")]
    [TestCase("Lieber Sie", "formal")]
    [TestCase("Ja", null)]
    [TestCase("Du ist nicht recht", null)]
    public void The_address_form_needs_the_word_of_the_owner(string answer, string? expected)
    {
        Read(Assistant("Ich sage du. Ist das recht?"), Owner(answer)).AddressForm.ShouldBe(expected);
    }

    [Test]
    public void Two_different_answers_leave_the_field_empty()
    {
        var prefill = Read(Assistant(TownQuestion), Owner("Beispielwil"), Assistant(TownQuestion), Owner("Musterdorf"));

        prefill.HomeTown.ShouldBeNull();
    }

    [Test]
    public void Pasted_text_never_counts()
    {
        var pasted = new RunMessageView(RunMessageRole.Owner, "x",
            [new MessageSegment(MessageSegmentKind.Pasted, "Beispielwil")]);

        Read(Assistant(TownQuestion), pasted).ShouldBe(AboutMePrefill.Empty);
    }

    [Test]
    public void The_value_never_comes_from_the_words_of_Ratio()
    {
        var summary = Assistant("Ich habe: du, Mira, genannt Mira, weiblich, 1234 Beispielwil in der Schweiz. " + TownQuestion);

        Read(summary, Owner("ok")).ShouldBe(AboutMePrefill.Empty);
    }

    [Test]
    public void The_assignment_of_the_memory_pass_stands_in_without_an_answer_and_only_for_words_of_this_conversation()
    {
        OwnerFactQuote[] facts =
        [
            new(AboutOwnerField.Town, "Zuhause bin ich in Beispielwil, Schweiz"),
            new(AboutOwnerField.Name, "Ich bin Mira"),
            new(AboutOwnerField.Gender, "Ich bin eine Frau"),
        ];

        var prefill = AboutMePrefillReader.Read([Owner("Ich bin Mira. Zuhause bin ich in Beispielwil, Schweiz.")], facts);

        prefill.ShouldBe(new AboutMePrefill("Mira", null, null, null, "Beispielwil", "Schweiz"));
    }

    [Test]
    public void A_value_longer_than_the_field_is_left_out()
    {
        Read(Assistant(TownQuestion), Owner(new string('A', 80))).HomeTown.ShouldBeNull();
    }

    [Test]
    public void The_fixed_questions_stand_in_the_onboarding_guide_word_for_word()
    {
        var guide = File.ReadAllText(Path.Combine(
            Architecture.RepositoryPaths.ApiRoot(), "Application", "Orchestration", "Skills", "kennenlernen.md"));

        OnboardingQuestions.All.ShouldNotBeEmpty();
        OnboardingQuestions.All.ShouldAllBe(question => guide.Contains(question.Fragment, StringComparison.Ordinal));
    }

    private static AboutMePrefill Read(params RunMessageView[] messages) => AboutMePrefillReader.Read(messages, []);

    private static RunMessageView Owner(string text) =>
        new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
