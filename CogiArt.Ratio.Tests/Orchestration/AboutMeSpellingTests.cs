// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A pastime or subject the speech recognition tore apart takes the spelling of Ratio's reply, and nothing else ever does. Everything said is invented.
/// </summary>
[TestFixture]
public class AboutMeSpellingTests
{
    private const string PastimeQuestion = "Und womit verbringst du deine Zeit am liebsten?";

    [TestCase("Ein Wicklung von Apps", "Entwicklung von Apps also, schön.", "Entwicklung von Apps")]
    [TestCase("Ein Wicklung von Apps", "Schön, Entwicklung von Apps.", "Entwicklung von Apps")]
    [TestCase("Garten Arbeit", "Gartenarbeit also.", "Gartenarbeit")]
    [TestCase("Ein Wicklung von Apps", "Ein Wicklung von Apps? Meinst du Entwicklung von Apps?", "Ein Wicklung von Apps", Description = "Ratio repeats it as said")]
    [TestCase("Ein Wicklung von Apps", "Programmieren also.", "Ein Wicklung von Apps", Description = "Another word is no spelling")]
    [TestCase("Gartenarbeiten", "Gartenarbeit also.", "Gartenarbeiten", Description = "Another form of the word is no slip")]
    [TestCase("Fahrrad fahren", "Fahrrad zu fahren also.", "Fahrrad fahren")]
    [TestCase("go to museums", "Trips to museums, nice.", "go to museums", Description = "A word left out is no slip")]
    [TestCase("zu zweit wandern", "Zweit wandern.", "zu zweit wandern")]
    [TestCase("im Garten arbeiten", "Garten arbeiten, schön.", "im Garten arbeiten")]
    [TestCase("Ski fahren", "Skifahrer also.", "Ski fahren", Description = "Too short to tell a slip from another word")]
    public void Only_a_torn_word_takes_the_spelling_of_the_reply(string said, string reply, string expected)
    {
        Hobby(said, Assistant(reply)).ShouldBe(expected);
    }

    [TestCase("Nein, das stimmt so nicht.", "Ein Wicklung von Apps")]
    [TestCase("Falsch verstanden.", "Ein Wicklung von Apps")]
    [TestCase("Ja, genau.", "Entwicklung von Apps")]
    public void An_objection_keeps_what_was_said(string next, string expected)
    {
        Hobby("Ein Wicklung von Apps", Assistant("Entwicklung von Apps also."), Owner(next)).ShouldBe(expected);
    }

    [Test]
    public void A_spelling_that_no_longer_fits_keeps_the_owners_words()
    {
        var said = "Ein Wicklung von " + new string('a', 43);

        Hobby(said, Assistant("Entwwicklung von " + new string('a', 44) + ".")).ShouldBe(said);
    }

    [Test]
    public void Each_part_is_looked_at_alone()
    {
        var model = AboutMePrefill.Empty with { Hobby = "Wandern, Ein Wicklung von Apps", Interest = "Stern Kunde und Physik" };

        var prefill = AboutMePrefillReader.Read(
            [Assistant(PastimeQuestion), Owner("Wandern, Ein Wicklung von Apps, Stern Kunde und Physik"), Assistant("Wandern, Entwicklung von Apps, Sternkunde und Physik.")],
            [], model);

        prefill.ShouldBe(AboutMePrefill.Empty with { Hobby = "Wandern, Entwicklung von Apps", Interest = "Sternkunde und Physik" });
    }

    [Test]
    public void Words_of_Ratio_from_elsewhere_change_nothing()
    {
        AboutMePrefillReader.Read(
            [Assistant("Entwicklung von Apps? " + PastimeQuestion), Owner("Ein Wicklung von Apps"), Assistant("Schön."), Owner("Ja"), Assistant("Entwicklung von Apps.")],
            [], AboutMePrefill.Empty with { Hobby = "Ein Wicklung von Apps" }).Hobby.ShouldBe("Ein Wicklung von Apps");
    }

    private static string? Hobby(string said, params RunMessageView[] after) =>
        AboutMePrefillReader.Read([Assistant(PastimeQuestion), Owner(said + "."), .. after], [], AboutMePrefill.Empty with { Hobby = said }).Hobby;

    private static RunMessageView Owner(string text) => new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
