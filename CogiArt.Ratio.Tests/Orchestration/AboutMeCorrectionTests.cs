// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A later correction, values the card could not save and evasive answers. All names and places are invented.
/// </summary>
[TestFixture]
public class AboutMeCorrectionTests
{
    private const string NameQuestion = "Wie soll ich dich nennen?";
    private const string GenderQuestion = "Wie soll ich in Texten über dich schreiben: männlich, weiblich oder neutral?";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";
    private const string JobQuestion = "Was machst du beruflich, oder was hast du früher gemacht?";

    [TestCase("Nein, ich wohne in Thun.")]
    [TestCase("Nein, ich meinte Thun.")]
    [TestCase("Ich wohne nicht in Beispielwil, sondern in Thun.")]
    [TestCase("Nein, Thun.")]
    public void A_corrected_town_is_the_one_the_model_read_from_the_correction(string correction)
    {
        var model = AboutMePrefill.Empty with { HomeTown = "Thun" };

        var prefill = AboutMePrefillReader.Read(Town(correction), [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, "Thun", null));
    }

    [TestCase("Nein, ich wohne in Thun.")]
    [TestCase("Nein, ich meinte Thun.")]
    [TestCase("Ich wohne nicht mehr in Beispielwil.")]
    [TestCase("Das stimmt nicht.")]
    public void A_withdrawn_town_does_not_stay_without_the_model(string correction)
    {
        var prefill = AboutMePrefillReader.Read(Town(correction), [], AboutMePrefill.Empty);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, null, null));
    }

    [Test]
    public void The_town_the_model_names_counts_also_when_it_repeats_a_withdrawn_one()
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3400", HomeTown = "Beispielwil", Country = "Schweiz" };

        var prefill = AboutMePrefillReader.Read(Town("Nein, ich wohne in Thun."), [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe(("3400", "Beispielwil", "Schweiz"));
    }

    [TestCase("Ich arbeite nicht in Beispielwil, sondern in Thun.")]
    [TestCase("In Beispielwil gibt es keine Arbeit, ich pendle nach Thun.")]
    [TestCase("Meine Firma ist umgezogen, ich bin Schreinerin.")]
    [TestCase("Nein, ich lebe für die Musik.")]
    [TestCase("Nein, das möchte ich nicht nennen.")]
    public void An_answer_that_only_sounds_like_a_correction_empties_nothing_the_model_names(string answer)
    {
        var model = AboutMePrefill.Empty with { CallName = "Mira", PostalCode = "3400", HomeTown = "Beispielwil", Country = "Schweiz" };

        var prefill = AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Mira"), .. Town(answer)], [], model);

        prefill.ShouldBe(model);
    }

    [Test]
    public void The_name_the_person_returns_to_counts()
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Mira"), Assistant(JobQuestion), Owner("Nein, nenn mich Beni."), Assistant("Gut."), Owner("Ach nein, doch Mira.")],
            [], AboutMePrefill.Empty with { CallName = "Mira" });

        prefill.CallName.ShouldBe("Mira");
    }

    [Test]
    public void A_correction_within_the_same_message_counts()
    {
        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Ich heisse Mira. Nein, nenn mich Beni.")], [], AboutMePrefill.Empty with { CallName = "Beni" })
            .CallName.ShouldBe("Beni");
        AboutMePrefillReader.Read([Assistant(TownQuestion), Owner("3400 Beispielwil. Nein, Thun.")], [], AboutMePrefill.Empty with { PostalCode = "3400", HomeTown = "Thun" })
            .ShouldBe(AboutMePrefill.Empty with { HomeTown = "Thun" });
    }

    [Test]
    public void A_name_or_town_the_person_never_said_does_not_replace_the_read_one()
    {
        var model = AboutMePrefill.Empty with { CallName = "Lea", HomeTown = "Musterdorf", Country = "Italien" };

        var prefill = AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Mira"), .. Town("Gärtner")], [], model);

        prefill.ShouldBe(new AboutMePrefill("Mira", null, null, "3400", "Beispielwil", "Schweiz"));
    }

    [Test]
    public void A_corrected_name_is_the_one_the_model_read_and_the_town_stays()
    {
        var model = AboutMePrefill.Empty with { CallName = "Beni" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Mira"), Assistant(TownQuestion), Owner("Beispielwil"), Assistant(JobQuestion), Owner("Nein, nenn mich Beni.")],
            [], model);

        (prefill.CallName, prefill.HomeTown).ShouldBe(("Beni", "Beispielwil"));
    }

    [Test]
    public void A_corrected_gender_is_the_one_the_model_read()
    {
        var model = AboutMePrefill.Empty with { Gender = "male" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(GenderQuestion), Owner("weiblich"), Assistant(TownQuestion), Owner("Nein, ich meinte männlich.")], [], model);

        prefill.Gender.ShouldBe("male");
    }

    [TestCase("Nein, lieber nicht")]
    [TestCase("Nein, keine Lust")]
    [TestCase("Nein, Gärtner")]
    public void A_no_to_a_later_question_withdraws_nothing(string answer)
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("Beispielwil"), Assistant(JobQuestion), Owner(answer)], [], AboutMePrefill.Empty);

        prefill.HomeTown.ShouldBe("Beispielwil");
    }

    [TestCase("Soll ich dir die Nachrichten vorlesen?", "Nein, erzähl mir lieber einen Witz.")]
    [TestCase("Soll ich dir die Nachrichten vorlesen?", "Nein, das ist alles.")]
    [TestCase("Was machst du beruflich, oder was hast du früher gemacht?", "Ich bin nicht mehr Lehrer, sondern Gärtner.")]
    [TestCase("Was machst du beruflich, oder was hast du früher gemacht?", "Ich war Lehrer in Beispielwil. Jetzt arbeite ich nicht mehr.")]
    public void An_ordinary_later_answer_leaves_the_place(string asked, string answer)
    {
        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400 Beispielwil, Schweiz"), Assistant(asked), Owner(answer)], [], AboutMePrefill.Empty);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe(("3400", "Beispielwil", "Schweiz"));
    }

    [Test]
    public void A_late_objection_to_something_else_leaves_the_place()
    {
        var prefill = AboutMePrefillReader.Read(
            [.. Town("Gärtner"), Assistant("Morgen regnet es."), Owner("Das stimmt nicht.")], [], AboutMePrefill.Empty);

        prefill.HomeTown.ShouldBe("Beispielwil");
    }

    [TestCase("Nein, ich wohne in Thun.", null)]
    [TestCase("Nein, ich wohne in Thun in der Schweiz.", "Schweiz")]
    public void Beside_a_new_town_the_old_postal_code_never_stands_and_the_old_country_only_when_said_again(string correction, string? country)
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3400", HomeTown = "Thun", Country = "Schweiz" };

        var prefill = AboutMePrefillReader.Read(Town(correction), [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, "Thun", country));
    }

    [Test]
    public void A_corrected_name_from_the_model_is_capitalised()
    {
        var model = AboutMePrefill.Empty with { CallName = "beni" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Mira"), Assistant(JobQuestion), Owner("nein, nenn mich beni")], [], model);

        prefill.CallName.ShouldBe("Beni");
    }

    [TestCase("Ich wohne jetzt in Thun.")]
    [TestCase("Inzwischen bin ich in Thun daheim.")]
    public void A_new_town_said_without_any_signal_word_replaces_the_old_place(string said)
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3400", HomeTown = "Thun", Country = "Schweiz" };

        var prefill = AboutMePrefillReader.Read(Town(said), [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((null, "Thun", null));
    }

    [Test]
    public void A_new_name_said_without_any_signal_word_replaces_the_old_one()
    {
        var model = AboutMePrefill.Empty with { CallName = "Beni" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(NameQuestion), Owner("Mira"), Assistant(JobQuestion), Owner("Sag doch Beni zu mir.")], [], model);

        prefill.CallName.ShouldBe("Beni");
    }

    [TestCase("Ich arbeite in Thun.")]
    [TestCase("Meine Tochter wohnt in Thun.")]
    public void Another_town_the_model_does_not_take_as_home_leaves_the_place(string said)
    {
        var model = AboutMePrefill.Empty with { HomeTown = "Beispielwil" };

        var prefill = AboutMePrefillReader.Read(Town(said), [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe(("3400", "Beispielwil", "Schweiz"));
    }

    [TestCase("männlich", "Ach nein schreib lieber neutral über mich", null, null)]
    [TestCase("weiblich", "Äh männlich meinte ich vorhin", "male", "male")]
    [TestCase("weiblich", "Äh männlich meinte ich vorhin", null, null)]
    [TestCase("weiblich", "mein Bruder ist eher der männliche Typ", "female", "female")]
    public void A_later_word_for_another_way_of_writing_withdraws_the_read_one(string answer, string later, string? fromModel, string? expected)
    {
        var model = AboutMePrefill.Empty with { Gender = fromModel };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(GenderQuestion), Owner(answer), Assistant(TownQuestion), Owner("Beispielwil"), Assistant(JobQuestion), Owner(later)],
            [], model);

        (prefill.Gender, prefill.HomeTown).ShouldBe((expected, "Beispielwil"));
    }

    [TestCase("Du kannst mich ruhig duzen", "informal", "informal")]
    [TestCase("Ach, duz mich doch", null, null)]
    [TestCase("Hör auf mich zu siezen", null, null)]
    [TestCase("Mein Chef will, dass wir ihn siezen", "formal", "formal")]
    public void A_later_word_for_the_other_address_form_withdraws_the_read_one(string later, string? fromModel, string? expected)
    {
        var model = AboutMePrefill.Empty with { AddressForm = fromModel };

        var prefill = AboutMePrefillReader.Read(
            [Assistant("Ich sage du. Ist das recht?"), Owner("Lieber Sie"), Assistant(JobQuestion), Owner(later)], [], model);

        prefill.AddressForm.ShouldBe(expected);
    }

    [Test]
    public void A_corrected_postal_code_keeps_the_town_and_the_country()
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3604", HomeTown = "Thun", Country = "Schweiz" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3600 Thun, Schweiz"), Assistant(JobQuestion), Owner("Korrektur die Postleitzahl ist 3604")],
            [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe(("3604", "Thun", "Schweiz"));
    }

    [TestCase("männlich", "meine Frau ist auch weiblich falls dich das wundert", "male", "male")]
    [TestCase("männlich", "schreib über mich bitte als Frau", "female", "female")]
    [TestCase("männlich", "Ach nein schreib lieber neutral über mich", null, null)]
    [TestCase("männlich", "Gärtner", null, "male")]
    public void The_way_of_writing_the_model_names_counts(string answer, string later, string? fromModel, string? expected)
    {
        var model = AboutMePrefill.Empty with { Gender = fromModel };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(GenderQuestion), Owner(answer), Assistant(JobQuestion), Owner(later)], [], model);

        prefill.Gender.ShouldBe(expected);
    }

    [TestCase("Ja gern", "meinen Chef muss ich siezen", "informal", "informal")]
    [TestCase("Ja", "sag doch lieber Sie zu mir", "formal", "formal")]
    [TestCase("Sie", "Hör auf so förmlich zu sein und duz mich", "informal", "informal")]
    [TestCase("Sie", "Gärtner", null, "formal")]
    public void The_address_form_the_model_names_counts(string answer, string later, string? fromModel, string? expected)
    {
        var model = AboutMePrefill.Empty with { AddressForm = fromModel };

        var prefill = AboutMePrefillReader.Read(
            [Assistant("Ich sage du. Ist das recht?"), Owner(answer), Assistant(JobQuestion), Owner(later)], [], model);

        prefill.AddressForm.ShouldBe(expected);
    }

    [Test]
    public void A_corrected_postal_code_keeps_the_country_the_model_leaves_out()
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3604", HomeTown = "Thun" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3600 Thun, Schweiz"), Assistant(JobQuestion), Owner("Korrektur die Postleitzahl ist 3604")],
            [], model);

        (prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe(("3604", "Thun", "Schweiz"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void A_postal_code_said_without_a_town_does_not_stand_beside_a_later_town(bool leftByTheMemoryPass)
    {
        const string later = "Ich wohne jetzt in Thun.";
        OwnerFactQuote[] facts = leftByTheMemoryPass ? [new(AboutOwnerField.Town, later)] : [];

        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400"), Assistant(JobQuestion), Owner(later)], facts, AboutMePrefill.Empty with { HomeTown = "Thun" });

        (prefill.PostalCode, prefill.HomeTown).ShouldBe((null, "Thun"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void A_postal_code_said_before_its_town_stands_beside_it_when_the_model_names_both(bool askedAgain)
    {
        var model = AboutMePrefill.Empty with { PostalCode = "3400", HomeTown = "Beispielwil" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("3400"), Assistant(askedAgain ? TownQuestion : "Und der Ort?"), Owner("Beispielwil")], [], model);

        (prefill.PostalCode, prefill.HomeTown).ShouldBe(("3400", "Beispielwil"));
    }

    [Test]
    public void Two_work_places_are_joined_so_that_the_card_can_save_them()
    {
        var answer = "{\"workPlace\":\"Musterfeld, Musterdorf\"}";

        AboutMeModelAnswer.Read(answer, "Ich arbeite in Musterfeld und in Musterdorf.").WorkPlace.ShouldBe("Musterfeld / Musterdorf");
    }

    [Test]
    public void A_value_the_house_would_refuse_is_not_suggested()
    {
        var model = AboutMePrefill.Empty with { HomeTown = "Beispielwil, Schweiz", PostalCode = "1234" };

        var prefill = AboutMePrefillReader.Read([Owner("Ich bin aus Beispielwil, Schweiz")], [], model);

        (prefill.PostalCode, prefill.HomeTown).ShouldBe((null, null));
    }

    [TestCase("Nö")]
    [TestCase("Jo")]
    [TestCase("Sicher")]
    [TestCase("Vielleicht")]
    [TestCase("Nix")]
    public void An_evasive_answer_is_no_name(string answer)
    {
        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner(answer)], []).CallName.ShouldBeNull();
    }

    [Test]
    public void A_short_name_asked_for_by_words_stays()
    {
        AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Nenn mich Jo")], []).CallName.ShouldBe("Jo");
    }

    [TestCase("Irgendwo bei Bern")]
    [TestCase("Hier")]
    [TestCase("Daheim")]
    [TestCase("Unterschiedlich")]
    public void An_evasive_answer_is_no_town(string answer)
    {
        var model = AboutMePrefill.Empty with { HomeTown = answer };

        AboutMePrefillReader.Read([Assistant(TownQuestion), Owner(answer)], [], model).HomeTown.ShouldBeNull();
    }

    private static RunMessageView[] Town(string correction) =>
        [Assistant(TownQuestion), Owner("3400 Beispielwil, Schweiz"), Assistant(JobQuestion), Owner(correction)];

    private static RunMessageView Owner(string text) =>
        new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
