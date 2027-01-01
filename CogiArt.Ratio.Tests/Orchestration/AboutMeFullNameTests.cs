// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// First and last name for «About me»: only exactly two words are clear. All names are invented.
/// </summary>
[TestFixture]
public class AboutMeFullNameTests
{
    private const string NameQuestion = "Wie soll ich dich nennen?";

    [TestCase("Ich heisse Mira Muster.")]
    [TestCase("Ich heiße Mira Muster")]
    [TestCase("Mein Name ist Mira Muster.")]
    [TestCase("Ich bin Mira Muster.")]
    [TestCase("Hallo, ich heisse Mira Muster, du kannst mich Mimi nennen.")]
    [TestCase("Ich heisse Mira Muster und wohne in Beispielwil.")]
    public void Two_words_are_first_and_last_name(string answer) =>
        Name(Assistant(NameQuestion), Owner(answer)).ShouldBe(("Mira", "Muster"));

    [TestCase("Ich heisse Mira.")]
    [TestCase("Ich heisse Mira Anna Muster.")]
    [TestCase("Ich heisse Mira von Muster.")]
    [TestCase("Ich heisse Mira Muster von Beispiel.")]
    [TestCase("Ich heisse Frau Muster.")]
    [TestCase("Ich heisse Doktor Muster.")]
    [TestCase("Mein Name ist nicht Mira Muster.")]
    [TestCase("Meine Schwester heisst Mira Muster.")]
    [TestCase("Ich heisse Mira Muster. Nein, ich heisse Mira Meister.")]
    [TestCase("Ich heisse Mira Muster. Nein, nicht Muster.")]
    [TestCase("Ich heisse Mira Muster. Ich heisse Lena.")]
    [TestCase("Ich heisse Anna Maria.", Description = "Two given names")]
    [TestCase("Ich heisse Hans Peter.")]
    [TestCase("Ich heisse Karl Heinz.")]
    [TestCase("Je m'appelle Jean Pierre.")]
    [TestCase("Mi chiamo Gian Paolo.")]
    [TestCase("Ich heisse Muster Mira.", Description = "The other way round")]
    [TestCase("Ich heisse Mira Muster, nein, Meier.")]
    [TestCase("Ich heisse Mira Muster, falsch, Mira Meier.")]
    [TestCase("Ich heisse Mira Muster. Nein, der Nachname ist Meier.")]
    [TestCase("Ich heisse Mira Muster. Der Nachname ist Meier.")]
    [TestCase("Ich heisse Mira Muster. Das ist falsch.")]
    [TestCase("Ich bin Tante Mimi.")]
    [TestCase("Ich bin Onkel Muster.")]
    [TestCase("Ich bin Zia Muster.")]
    [TestCase("Ich heisse Mira Nein.")]
    public void Anything_else_leaves_both_empty(string answer) =>
        Name(Assistant(NameQuestion), Owner(answer)).ShouldBe((null, null));

    [TestCase("Nein, der Nachname ist Meier.")]
    [TestCase("Nein, das ist falsch.")]
    [TestCase("Das stimmt nicht.")]
    public void A_reply_against_it_empties_both(string reply) =>
        Name(Assistant(NameQuestion), Owner("Ich heisse Mira Muster."), Assistant("Schön, Mira."), Owner(reply)).ShouldBe((null, null));

    [Test]
    public void A_word_about_the_name_empties_both_later_too_and_any_other_no_does_not()
    {
        RunMessageView[] start = [Assistant(NameQuestion), Owner("Ich heisse Mira Muster."), Assistant("Schön."), Owner("Ich wohne nicht in der Stadt."), Assistant("Gut.")];

        Name([.. start, Owner("Nein, danke.")]).ShouldBe(("Mira", "Muster"));
        Name([.. start, Owner("Und wie ist dein Name?")]).ShouldBe(("Mira", "Muster"));
        Name([.. start, Owner("Mein Name ist Muster.")]).ShouldBe((null, null));
        Name([.. start, Owner("Der Nachname ist Meier.")]).ShouldBe((null, null));
    }

    [Test]
    public void I_am_counts_only_after_the_question_about_the_name()
    {
        Name(Owner("Ich bin Schweizer Bürger.")).ShouldBe((null, null));
        Name(Owner("Ich heisse Mira Muster.")).ShouldBe(("Mira", "Muster"));
    }

    [Test]
    public void A_single_name_stays_the_call_name_alone()
    {
        var prefill = AboutMePrefillReader.Read([Assistant(NameQuestion), Owner("Ich heisse Mira.")], []);

        prefill.ShouldBe(AboutMePrefill.Empty with { CallName = "Mira" });
    }

    [Test]
    public void The_same_name_said_twice_or_shortened_stays()
    {
        Name(Owner("Ich heisse Mira Muster."), Assistant("Schön."), Owner("Ich heisse Mira.")).ShouldBe(("Mira", "Muster"));
    }

    private static (string?, string?) Name(params RunMessageView[] messages)
    {
        var prefill = AboutMePrefillReader.Read(messages, []);
        return (prefill.FirstName, prefill.LastName);
    }

    private static RunMessageView Owner(string text) =>
        new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
