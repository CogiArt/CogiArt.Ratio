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

    [TestCase("Ich bin Mira", null)]
    [TestCase("I am Mira", null)]
    [TestCase("Herrn", null)]
    [TestCase("Überspringen", null)]
    [TestCase("Nenn mich Herrn", null)]
    [TestCase("Nenn mich Mimi", "Mimi")]
    [TestCase("Ich heisse Mira", "Mira")]
    [TestCase("Ich bin Mira, und du ist recht.", null)]
    [TestCase("Ich heisse Mira, aber alle sagen Mimi", null)]
    [TestCase("Frau", null)]
    [TestCase("Herr", null)]
    [TestCase("Stopp", null)]
    [TestCase("Warum", null)]
    [TestCase("Wozu", null)]
    [TestCase("Nenn mich Frau Muster", null)]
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
    [TestCase("Ich bin eine Frau", "female")]
    [TestCase("Meine Frau sagt das auch", null)]
    [TestCase("neutral, ich bin ein Mann", null)]
    [TestCase("Schreib an meinen Mann", null)]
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
    [TestCase("1234 Beispielwil Schweiz", "1234", "Beispielwil", "Schweiz")]
    [TestCase("Beispielwil Deutschland", null, "Beispielwil", "Deutschland")]
    [TestCase("Ich wohne in Beispielwil", null, "Beispielwil", null)]
    [TestCase("Ich lebe jetzt in Beispielwil", null, "Beispielwil", null)]
    [TestCase("Ich arbeite in Beispielwil", null, null, null)]
    [TestCase("Geboren in Beispielwil", null, null, null)]
    [TestCase("Herrn", null, null, null)]
    [TestCase("Überspringen", null, null, null)]
    [TestCase("1234 Überspringen", null, null, null)]
    [TestCase("Beispielwil BE", null, null, null)]
    [TestCase("Burgdorf BE", null, null, null)]
    [TestCase("Kopenhagen Dänemark", null, null, null)]
    [TestCase("Frankfurt am Main", null, "Frankfurt am Main", null)]
    [TestCase("privat", null, null, null)]
    [TestCase("Privat", null, null, null)]
    public void A_short_answer_to_the_town_question_gives_town_country_and_postal_code(string answer, string? postalCode, string? town, string? country)
    {
        var prefill = Read(Assistant(TownQuestion), Owner(answer));

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((postalCode, town, country));
    }

    [TestCase("Du ist recht", "informal")]
    [TestCase("Ja, du", "informal")]
    [TestCase("Lieber Sie", "formal")]
    [TestCase("Bitte Sie", "formal")]
    [TestCase("Sie ist gut", "formal")]
    [TestCase("Sie können mich duzen", "informal")]
    [TestCase("Bitte siezen", "formal")]
    [TestCase("duzen oder siezen, egal", null)]
    [TestCase("Wie du willst", null)]
    [TestCase("Ja", "informal")]
    [TestCase("Ja klar", "informal")]
    [TestCase("Okay", "informal")]
    [TestCase("Ja, das ist recht", "informal")]
    [TestCase("Hör auf mich zu siezen", null)]
    [TestCase("Das Siezen können wir lassen", null)]
    [TestCase("Lass das Duzen", null)]
    [TestCase("Bitte mit dem Siezen aufhören", null)]
    [TestCase("Gern", "informal")]
    [TestCase("Passt", "informal")]
    [TestCase("Du ist nicht recht", null)]
    public void The_address_form_takes_only_a_clear_answer(string answer, string? expected)
    {
        Read(Assistant("Ich sage du. Ist das recht?"), Owner(answer)).AddressForm.ShouldBe(expected);
    }

    [TestCase("Ja")]
    [TestCase("Gern")]
    [TestCase("Passt")]
    public void A_bare_yes_to_the_question_about_Sie_says_nothing(string answer)
    {
        Read(Assistant("Bleiben wir beim Sie, oder ist Du recht?"), Owner(answer)).AddressForm.ShouldBeNull();
    }

    [Test]
    public void Two_different_answers_leave_the_field_empty()
    {
        var prefill = Read(Assistant(TownQuestion), Owner("Beispielwil"), Assistant(TownQuestion), Owner("Musterdorf"));

        prefill.HomeTown.ShouldBeNull();
    }

    [Test]
    public void Two_different_towns_leave_the_postal_code_and_the_country_empty_too()
    {
        var prefill = Read(Assistant(TownQuestion), Owner("1234 Beispielwil, Schweiz"), Assistant(TownQuestion), Owner("Musterdorf"));

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, null, null));
    }

    [Test]
    public void An_answer_and_an_assigned_sentence_that_differ_leave_the_field_empty()
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("1234 Beispielwil"), Owner("Ich wohne in Musterdorf")],
            [new(AboutOwnerField.Town, "Ich wohne in Musterdorf")]);

        (prefill.PostalCode, prefill.HomeTown).ShouldBe((null, null));
    }

    [TestCase("Ich wohne nicht mehr in Bern.", "in Bern")]
    [TestCase("Wohne ich in Bern?", "in Bern")]
    [TestCase("Ich wohne in Bernhausen.", "Ich wohne in Bern")]
    public void An_assigned_quote_is_read_as_the_whole_sentence_it_stands_in_at_word_bounds(string said, string quote)
    {
        AboutMePrefillReader.Read([Owner(said)], [new(AboutOwnerField.Town, quote)]).HomeTown.ShouldBeNull();
    }

    [TestCase("Nein, ich wohne in Thun.", "ich wohne in Thun")]
    [TestCase("Das stimmt nicht, ich wohne in Thun.", "ich wohne in Thun")]
    [TestCase("Nicht Burgdorf, sondern Thun.", "sondern Thun")]
    [TestCase("Ich bin nach Thun gezogen.", "Ich bin nach Thun gezogen")]
    [TestCase("Ich wohne nicht mehr in Burgdorf.", "in Burgdorf")]
    [TestCase("Das stimmt nicht. Ich bin umgezogen.", "Das stimmt nicht. Ich bin umgezogen")]
    public void A_correction_that_gives_no_value_empties_the_whole_place(string said, string quote)
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400 Burgdorf, Schweiz"), Owner(said)], [new(AboutOwnerField.Town, quote)]);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, null, null));
    }

    [Test]
    public void A_country_sentence_that_gives_no_value_empties_the_whole_place()
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400 Burgdorf, Schweiz"), Owner("Nicht in der Schweiz.")],
            [new(AboutOwnerField.Country, "in der Schweiz")]);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, null, null));
    }

    [TestCase("Nein, ich heisse Mira.", "ich heisse Mira")]
    [TestCase("Ich bin Eva.", "Ich bin Eva")]
    public void A_name_sentence_that_gives_no_value_empties_the_call_name(string said, string quote)
    {
        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Eva"), Owner(said)], [new(AboutOwnerField.Name, quote)])
            .CallName.ShouldBeNull();
    }

    [TestCase("Ich heisse Eva Muster. Nenn mich Eva.", "Ich heisse Eva Muster")]
    [TestCase("Eva Muster, aber alle sagen Eva. Nenn mich Eva.", "Eva Muster, aber alle sagen Eva")]
    public void A_sentence_of_the_answer_itself_never_disputes_the_field(string answer, string quote)
    {
        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner(answer)], [new(AboutOwnerField.Name, quote)])
            .CallName.ShouldBe("Eva");
    }

    [Test]
    public void A_later_correction_still_disputes_beside_a_sentence_of_the_answer()
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Ich heisse Eva Muster. Nenn mich Eva."), Owner("Nein, ich heisse Mira.")],
            [new(AboutOwnerField.Name, "Ich heisse Eva Muster"), new(AboutOwnerField.Name, "ich heisse Mira")]);

        prefill.CallName.ShouldBeNull();
    }

    [Test]
    public void A_second_sentence_of_a_town_answer_leaves_the_town()
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400 Burgdorf. Das ist in der Schweiz.")],
            [new(AboutOwnerField.Country, "Das ist in der Schweiz")]);

        (prefill.PostalCode, prefill.HomeTown).ShouldBe(("3400", "Burgdorf"));
    }

    [Test]
    public void Every_fixed_question_of_the_guide_counts_as_still_asking()
    {
        var guide = File.ReadAllText(Path.Combine(
            Architecture.RepositoryPaths.ApiRoot(), "Application", "Orchestration", "Skills", "kennenlernen.md"));
        var questions = System.Text.RegularExpressions.Regex.Matches(
                guide, @"^ {3}\d\. «(?<q>[^»]+)»|«(?<q>(?:W|Und w)[^»]* Sie\b[^»]*)»|«(?<q>Welche[rn] [^»]+\?)»",
                System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(match => match.Groups["q"].Value)
            .ToList();

        questions.Count.ShouldBe(12);
        questions.ShouldAllBe(question => OnboardingQuestions.StillAsks(question));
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
            new(AboutOwnerField.Town, "Ich wohne in Beispielwil, Schweiz"),
            new(AboutOwnerField.Name, "Ich heisse Mira"),
            new(AboutOwnerField.Gender, "Ich bin eine Frau"),
        ];

        var prefill = AboutMePrefillReader.Read([Owner("Ich heisse Mira. Ich bin eine Frau. Ich wohne in Beispielwil, Schweiz.")], facts);

        prefill.ShouldBe(new AboutMePrefill("Mira", null, "female", null, "Beispielwil", "Schweiz"));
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

        OnboardingQuestions.Current.ShouldNotBeEmpty();
        OnboardingQuestions.Current.ShouldAllBe(question => guide.Contains(question.Fragment, StringComparison.Ordinal));
        guide.ShouldContain(OnboardingQuestions.Stopping);
        OnboardingQuestions.Earlier.ShouldAllBe(question => !guide.Contains(question.Fragment, StringComparison.Ordinal));
        var numbered = System.Text.RegularExpressions.Regex.Matches(guide, @"^   (\d)\. «(.+)»\r?$", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(match => match.Groups[2].Value).ToList();
        numbered.ShouldBe(
        [
            "Wie soll ich dich nennen?", "Wie soll ich in Texten über dich schreiben: männlich, weiblich oder neutral?",
            "Wo wohnst du? Postleitzahl, Ort und Land genügen.", "Was machst du beruflich, oder was hast du früher gemacht?",
            "Und womit verbringst du deine Zeit am liebsten?",
        ]);
        numbered.ShouldAllBe(question => OnboardingQuestions.StillAsks(question));
        string[] formal =
        [
            "Wie darf ich Sie nennen?", "Wie soll ich in Texten über Sie schreiben: männlich, weiblich oder neutral?",
            "Wo wohnen Sie? Postleitzahl, Ort und Land genügen.", "Was machen Sie beruflich, oder was haben Sie früher gemacht?",
            "Und womit verbringen Sie Ihre Zeit am liebsten?",
        ];
        formal.ShouldAllBe(question => guide.Contains(question, StringComparison.Ordinal) && OnboardingQuestions.StillAsks(question));
    }

    [Test]
    public void The_opening_asks_only_for_the_name_and_an_answer_to_it_takes_the_du()
    {
        const string opening = "Hallo, ich bin Ratio, eine KI. Ich sage du; wenn dir Sie lieber ist, sag es. Wie soll ich dich nennen?";

        Read(Assistant(opening), Owner("Mira")).ShouldBe(AboutMePrefill.Empty with { CallName = "Mira", AddressForm = "informal" });
        Read(Assistant(opening), Owner("Ja")).ShouldBe(AboutMePrefill.Empty);
    }

    [TestCase("Was machst du beruflich, oder was hast du früher gemacht?")]
    [TestCase("Worauf soll ich achten, wenn ich dir antworte? Zum Beispiel: kurz halten.")]
    [TestCase("Ich sage du. Ist das recht?")]
    [TestCase("Wie heisst du mit Vor- und Nachnamen, und wie soll ich dich nennen?")]
    public void A_question_of_today_or_of_an_earlier_guide_is_still_known(string question) =>
        OnboardingQuestions.StillAsks(question).ShouldBeTrue();

    [TestCase("nenn mich bitte Mira")]
    [TestCase("Ich heisse Mira Muster, nenn mich doch einfach Mira.")]
    [TestCase("Nennen Sie mich lieber Mira")]
    [TestCase("Please call me just Mira")]
    public void The_nickname_is_read_over_a_filler_word(string answer)
    {
        Read(Assistant(NameQuestion), Owner(answer)).CallName.ShouldBe("Mira");
    }

    [Test]
    public void What_the_model_names_beside_the_persons_words_only_fills_a_gap()
    {
        var model = new AboutMePrefill("Lea", "informal", "male", "4321", "Beispielwil", "Schweiz");

        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Mira"), Assistant(GenderQuestion), Owner("neutral"), Assistant(TownQuestion), Owner("1234 Beispielwil")], [], model);

        prefill.ShouldBe(new AboutMePrefill("Mira", "informal", null, "1234", "Beispielwil", null));
    }

    [Test]
    public void Of_two_answers_the_one_the_model_names_counts_and_without_the_model_none()
    {
        var model = new AboutMePrefill("Lea", null, null, "1234", "Musterdorf", "Schweiz");

        RunMessageView[] messages =
        [
            Assistant(NameQuestion), Owner("Mira"), Assistant(NameQuestion), Owner("Lea"),
            Assistant(TownQuestion), Owner("Beispielwil"), Assistant(TownQuestion), Owner("Musterdorf"),
        ];

        AboutMePrefillReader.Read(messages, [], model).ShouldBe(new AboutMePrefill("Lea", null, null, "1234", "Musterdorf", null));
        AboutMePrefillReader.Read(messages, [], AboutMePrefill.Empty).ShouldBe(AboutMePrefill.Empty);
        AboutMePrefillReader.Read(messages, []).ShouldBe(AboutMePrefill.Empty);
    }

    [TestCase("nenn mich mira", "Mira")]
    [TestCase("nenn mich Mira", "Mira")]
    public void The_name_to_be_called_starts_with_a_capital_letter(string answer, string expected)
    {
        var model = AboutMePrefill.Empty with { CallName = "mira" };

        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner(answer)], [], model).CallName.ShouldBe(expected);
    }

    [TestCase(AboutOwnerField.Occupation)]
    [TestCase(AboutOwnerField.Hobby)]
    public void A_sentence_left_for_job_or_pastime_is_no_town(AboutOwnerField field)
    {
        AboutMePrefillReader.Read([Assistant(TownQuestion), Owner("Beispielwil"), Owner("Gärtner")], [new(field, "Gärtner")])
            .ShouldBe(AboutMePrefill.Empty with { HomeTown = "Beispielwil" });
    }

    [Test]
    public void Job_pastime_subject_and_work_place_come_from_the_model_alone()
    {
        var model = AboutMePrefill.Empty with { Occupation = "Gärtner", Hobby = "Wandern", Interest = "Astronomie", WorkPlace = "Musterfeld" };

        AboutMePrefillReader.Read([Owner("Hallo")], [], model).ShouldBe(model);
    }

    private static AboutMePrefill Read(params RunMessageView[] messages) => AboutMePrefillReader.Read(messages, []);

    private static RunMessageView Owner(string text) =>
        new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
