// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Masking;
using CogiArt.Ratio.Api.Application.Masking;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>Which names and postal codes of the owner's own words are taken as values a cloud model never gets.</summary>
[TestFixture]
public class HeardOwnerValuesTests
{
    private const string NameQuestion = "Wie soll ich dich nennen?";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";

    [TestCase("Zzanna", "Zzanna")]
    [TestCase("Zzanna.", "Zzanna")]
    [TestCase("Einfach Zzanna bitte", "Zzanna")]
    [TestCase("Ja, gern: Zzanna Muster", "Zzanna Muster")]
    [TestCase("Ich heisse Zzanna Muster und wohne in Bern", "Zzanna Muster")]
    [TestCase("Ich bin die Zzanna", "Zzanna")]
    [TestCase("Nenn mich bitte Zzanna", "Zzanna")]
    [TestCase("Nenn mich Jo", "Jo")]
    [TestCase("My name is Zzanna", "Zzanna")]
    [TestCase("Je m’appelle Zzanna", "Zzanna")]
    [TestCase("Mi chiamo Zzanna", "Zzanna")]
    [TestCase("Zzanna Müller-Lüdenscheidt", "Zzanna Müller-Lüdenscheidt")]
    [TestCase("Zzbeat von Muster", "Zzbeat von Muster")]
    public void The_answer_to_the_question_gives_the_name(string answer, string name) =>
        Values(NameQuestion, answer).ShouldBe([(LlmMaskKind.Name, name)]);

    [TestCase("Ich heisse Dr. Zzanna Muster", "Zzanna Muster")]
    [TestCase("Prof. Dr. Zzanna Muster", "Zzanna Muster")]
    [TestCase("Dr. med. Zzanna Muster", "Zzanna Muster")]
    [TestCase("Frau Muster", "Muster")]
    [TestCase("Ich bin Herr Muster", "Muster")]
    [TestCase("Mein Name ist Dr.-Ing. Zzanna Muster", "Zzanna Muster")]
    [TestCase("lic. iur. Zzanna Muster", "Zzanna Muster")]
    [TestCase("I'm Mrs. Muster", "Muster")]
    [TestCase("Je m’appelle Mme Muster", "Muster")]
    [TestCase("Mi chiamo dott.ssa Zzanna Muster", "Zzanna Muster")]
    public void A_title_is_no_part_of_the_name(string answer, string name) => Values(NameQuestion, answer).ShouldBe([(LlmMaskKind.Name, name)]);

    [TestCase("Du kannst mich Zzanna nennen", "Zzanna")]
    [TestCase("Du darfst mich ruhig Zzanna nennen.", "Zzanna")]
    [TestCase("Du darfst Zzanna zu mir sagen", "Zzanna")]
    [TestCase("Du kannst Zzanna sagen", "Zzanna")]
    [TestCase("Sag Zzanna zu mir", "Zzanna")]
    [TestCase("Sag einfach «Zzanna» zu mir", "Zzanna")]
    [TestCase("Ich heisse übrigens Zzanna", "Zzanna")]
    [TestCase("Ich heisse eigentlich Zzanna Muster", "Zzanna Muster")]
    [TestCase("You can call me Zzanna", "Zzanna")]
    [TestCase("My name is actually Zzanna", "Zzanna")]
    [TestCase("You can say Zzanna to me", "Zzanna")]
    [TestCase("Tu peux m’appeler Zzanna", "Zzanna")]
    [TestCase("Je m’appelle d’ailleurs Zzanna", "Zzanna")]
    [TestCase("Puoi chiamarmi Zzanna", "Zzanna")]
    [TestCase("Mi chiamo comunque Zzanna", "Zzanna")]
    [TestCase("ich heisse zzanna", "zzanna")]
    [TestCase("nenn mich bitte zzanna und duze mich", "zzanna")]
    [TestCase("my name is zzanna.", "zzanna")]
    [TestCase("Hallo, ich bin Zzanna", "Zzanna")]
    [TestCase("Hi Ratio, I'm Zzanna. What is on today?", "Zzanna")]
    [TestCase("Ich bin Dr. Zzanna Muster", "Zzanna Muster")]
    [TestCase("ich heisse frei", "Frei")]
    public void A_name_counts_without_the_question_in_every_usual_form(string said, string name) =>
        Values("Womit kann ich helfen?", said).ShouldBe([(LlmMaskKind.Name, name)]);

    [Test]
    public void A_small_full_name_counts_as_written_and_with_capitals() =>
        Values("Womit kann ich helfen?", "ich heisse zzanna muster").ShouldBe([(LlmMaskKind.Name, "Zzanna Muster"), (LlmMaskKind.Name, "zzanna muster")]);

    [TestCase("Ich bin Rentner")]
    [TestCase("Ich bin Zzanna und müde")]
    [TestCase("Hallo, ich bin Rentner")]
    [TestCase("Hallo, ich bin müde")]
    [TestCase("Nenn mich so")]
    [TestCase("call me later")]
    [TestCase("ich heisse nicht so")]
    [TestCase("Sag mir, was heute läuft")]
    [TestCase("Kannst du Zzanna sagen, dass ich komme?")]
    public void Without_the_question_a_state_or_a_doubt_gives_no_name(string said) => Values("Womit kann ich helfen?", said).ShouldBeEmpty();

    [TestCase("Ich bin Rentner")]
    [TestCase("Rentnerin.")]
    [TestCase("weiter")]
    [TestCase("später")]
    [TestCase("Herr Dr.")]
    public void A_state_a_title_or_an_evasion_is_no_answer_to_the_question(string answer) => Values(NameQuestion, answer).ShouldBeEmpty();

    [TestCase("zzanna")]
    [TestCase("einfach zzanna bitte")]
    public void A_small_answer_counts(string answer) => Values(NameQuestion, answer).ShouldBe([(LlmMaskKind.Name, "zzanna")]);

    [TestCase("Zzanna. Nein, Zzanne.")]
    [TestCase("Zzanna oder Zzanne")]
    public void Every_name_of_an_answer_counts_also_one_taken_back(string answer) =>
        Values(NameQuestion, answer).ShouldBe([(LlmMaskKind.Name, "Zzanna"), (LlmMaskKind.Name, "Zzanne")]);

    [TestCase("Weiter")]
    [TestCase("Genug.")]
    [TestCase("Ich heisse nicht Ratio, das bist du")]
    [TestCase("Ratio")]
    [TestCase("Das ist privat")]
    [TestCase("Wozu brauchst du das?")]
    public void An_answer_without_a_name_gives_none(string answer) => Values(NameQuestion, answer).ShouldBeEmpty();

    [Test]
    public void A_name_said_without_the_question_counts_when_it_is_introduced()
    {
        Values("Womit kann ich helfen?", "Hallo, ich heisse Zzanna. Was läuft heute?").ShouldBe([(LlmMaskKind.Name, "Zzanna")]);
        Values("Womit kann ich helfen?", "Ich bin Schreiner. Zzanna.").ShouldBeEmpty();
    }

    [TestCase("3000 Bern", "3000")]
    [TestCase("Ich wohne in 80331 München.", "80331")]
    [TestCase("Bern, PLZ 3000, seit 2015", "3000")]
    public void The_answer_to_the_question_for_the_place_gives_the_postal_code(string answer, string code) =>
        Values(TownQuestion, answer).ShouldBe([(LlmMaskKind.Address, code)]);

    [TestCase("achttausend Zürich", "achttausend", "8000")]
    [TestCase("Ich wohne in acht null null null Zürich", "acht null null null", "8000")]
    public void A_postal_code_in_words_counts_as_said_and_in_figures(string answer, string said, string code) =>
        Values(TownQuestion, answer).ShouldBe([(LlmMaskKind.Address, said), (LlmMaskKind.Address, code)]);

    [Test]
    public void A_number_said_elsewhere_is_no_postal_code() => Values("Womit kann ich helfen?", "Rechne 3000 mal 4.").ShouldBeEmpty();

    [Test]
    public void Pasted_text_gives_nothing() =>
        HeardOwnerValues.Read([Ratio(NameQuestion), new RunMessageView(RunMessageRole.Owner, "Zzanna", [new MessageSegment(MessageSegmentKind.Pasted, "Zzanna")])])
            .ShouldBeEmpty();

    private static List<(LlmMaskKind Kind, string Value)> Values(string question, string answer) =>
        HeardOwnerValues.Read([Ratio(question), new RunMessageView(RunMessageRole.Owner, answer, [new MessageSegment(MessageSegmentKind.Speech, answer)])])
            .Select(value => (value.Kind, value.Value)).ToList();

    private static RunMessageView Ratio(string text) => new(RunMessageRole.Assistant, text, []);
}
