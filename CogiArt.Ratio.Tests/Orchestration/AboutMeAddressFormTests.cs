// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>Going on with the getting to know after «Ich sage du; …» says «du», decided by code; any doubt leaves the field empty.</summary>
[TestFixture]
public class AboutMeAddressFormTests
{
    private const string Opening = "Hallo, ich bin Ratio, eine KI. Ich sage du; wenn dir Sie lieber ist, sag es. Wie soll ich dich nennen?";
    private const string GenderQuestion = "Wie soll ich in Texten über dich schreiben: männlich, weiblich oder neutral?";

    [Test]
    public void An_answer_after_the_opening_says_du() => AddressForm(Assistant(Opening), Owner("Mira")).ShouldBe("informal");

    [Test]
    public void So_does_an_answer_to_a_later_question() =>
        AddressForm(Assistant(Opening), Owner("weiter"), Assistant(GenderQuestion), Owner("weiblich")).ShouldBe("informal");

    [TestCase("Mira, gern informell")]
    [TestCase("Mira, informal is fine")]
    [TestCase("Mira Policek")]
    public void Other_words_leave_du(string said) => AddressForm(Assistant(Opening), Owner(said)).ShouldBe("informal");

    [TestCase("Ja")]
    [TestCase("weiter")]
    [TestCase("genug")]
    [TestCase("Wozu?")]
    public void What_is_no_answer_says_nothing(string said) => AddressForm(Assistant(Opening), Owner(said)).ShouldBeNull();

    [TestCase("Mira. Können Sie mir helfen?")]
    [TestCase("Mira, und ich danke Ihnen")]
    [TestCase("Mira. Ihre Fragen sind kurz.")]
    [TestCase("Mira, aber sie ist mir lieber")]
    [TestCase("Mira, bitte nicht duzen")]
    [TestCase("Mira, du ist mir nicht recht")]
    [TestCase("Mira. Bitte förmlich.")]
    [TestCase("Mira, Höflichkeitsform bitte")]
    [TestCase("Mira, bitte formell")]
    [TestCase("Mira. Formal, please.")]
    [TestCase("Mira, the polite form please")]
    [TestCase("Mira. Plutôt formel.")]
    [TestCase("Mira, je préfère le vouvoiement")]
    [TestCase("Mira, la forme de politesse")]
    [TestCase("Mira. Preferisco il Lei.")]
    [TestCase("Mira, la forma di cortesia")]
    [TestCase("Mira, la forma cortese")]
    [TestCase("Mira, in modo formale")]
    public void A_word_that_may_ask_for_the_other_form_leaves_it_open(string said) => AddressForm(Assistant(Opening), Owner(said)).ShouldNotBe("informal");

    [Test]
    public void The_word_counts_in_any_message()
    {
        AddressForm(Owner("Guten Tag, können Sie mir helfen?"), Assistant(Opening), Owner("Mira")).ShouldBeNull();
        AddressForm(Assistant(Opening), Owner("Mira"), Assistant(GenderQuestion), Owner("Was meinen Sie damit?")).ShouldBeNull();
    }

    [Test]
    public void Without_the_opening_an_answer_says_nothing() => AddressForm(Assistant("Wie soll ich dich nennen?"), Owner("Mira")).ShouldBeNull();

    [Test]
    public void The_model_is_not_needed_and_what_it_read_stays()
    {
        RunMessageView[] messages = [Assistant(Opening), Owner("Mira")];

        AboutMePrefillReader.Read(messages, [], AboutMePrefill.Empty).AddressForm.ShouldBe("informal");
        AboutMePrefillReader.Read(messages, [], AboutMePrefill.Empty with { AddressForm = "formal" }).AddressForm.ShouldBe("formal");
    }

    [Test]
    public void The_opening_is_known_by_the_words_of_the_guide()
    {
        var guide = File.ReadAllText(Path.Combine(
            Architecture.RepositoryPaths.ApiRoot(), "Application", "Orchestration", "Skills", "kennenlernen.md"));

        guide.ShouldContain(OnboardingQuestions.OpeningAddress);
        Opening.ShouldContain(OnboardingQuestions.OpeningAddress);
    }

    private static string? AddressForm(params RunMessageView[] messages) => AboutMePrefillReader.Read(messages, []).AddressForm;

    private static RunMessageView Owner(string text) => new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
