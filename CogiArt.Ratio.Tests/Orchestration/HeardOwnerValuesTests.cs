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
