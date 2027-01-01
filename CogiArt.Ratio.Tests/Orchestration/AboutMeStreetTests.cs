// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The owner's own street and house number, read by code from their own words alone: rather empty than wrong. All names, places and
/// addresses are invented.
/// </summary>
[TestFixture]
public class AboutMeStreetTests
{
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";

    [TestCase("Musterweg 7, 1234 Beispielwil, Schweiz", "Musterweg 7", "1234", "Beispielwil", "Schweiz")]
    [TestCase("Ich wohne an der Mustergasse 12 in Beispielwil.", "Mustergasse 12", null, "Beispielwil", null)]
    [TestCase("Ich wohne in Beispielwil an der Mustergasse 12.", "Mustergasse 12", null, "Beispielwil", null)]
    [TestCase("1234 Beispielwil, Musterweg 7", "Musterweg 7", "1234", "Beispielwil", null)]
    [TestCase("Musterstr. 7, 1234 Beispielwil", "Musterstr. 7", "1234", "Beispielwil", null)]
    [TestCase("Musterplatz 7a 1234 Beispielwil", "Musterplatz 7a", "1234", "Beispielwil", null)]
    [TestCase("Musterplatz 7 b, 1234 Beispielwil", "Musterplatz 7b", "1234", "Beispielwil", null)]
    [TestCase("Alte Musterstrasse 7, 1234 Beispielwil", "Alte Musterstrasse 7", "1234", "Beispielwil", null)]
    [TestCase("Muster Strasse 7, 1234 Beispielwil", null, null, null, null)]
    [TestCase("Musterweg 7. 1234 Beispielwil.", "Musterweg 7", "1234", "Beispielwil", null)]
    [TestCase("Meine Adresse ist Im Musterfeld 7, 1234 Beispielwil", "Im Musterfeld 7", "1234", "Beispielwil", null)]
    public void A_street_with_its_number_is_read_beside_the_place(string answer, string? street, string? postalCode, string? town, string? country)
    {
        var prefill = Read(Assistant(TownQuestion), Owner(answer));

        (prefill.Street, prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((street, postalCode, town, country));
    }

    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig zweitausendvierhundertfünf Beispielwil in der Schweiz.", "Musterstrasse 38", "2405")]
    [TestCase("Meine Adresse ist Musterstraße achtunddreißig zweitausendvierhundertfünf Beispielwil in der Schweiz.", "Musterstraße 38", "2405")]
    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig zweitausend vierhundertfünf Beispielwil in der Schweiz.", "Musterstrasse 38", "2405")]
    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig vierundzwanzighundert Beispielwil in der Schweiz.", "Musterstrasse 38", "2400")]
    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig zwei vier null fünf Beispielwil in der Schweiz.", "Musterstrasse 38", "2405")]
    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig vierundzwanzig null fünf Beispielwil in der Schweiz.", "Musterstrasse 38", "2405")]
    [TestCase("Meine Adresse ist Musterstrasse achtunddreissig 2405 Beispielwil in der Schweiz.", "Musterstrasse 38", "2405")]
    [TestCase("Meine Adresse ist Musterstrasse zwölf a zweitausendfünf Beispielwil in der Schweiz.", "Musterstrasse 12a", "2005")]
    [TestCase("Meine Adresse ist Musterstrasse hundertzwei zweitausend Beispielwil in der Schweiz.", "Musterstrasse 102", "2000")]
    public void Two_numbers_in_words_are_told_apart(string answer, string street, string postalCode)
    {
        var prefill = Read(Assistant(TownQuestion), Owner(answer));

        (prefill.Street, prefill.PostalCode, prefill.HomeTown, prefill.Country).ShouldBe((street, postalCode, "Beispielwil", "Schweiz"));
    }

    [TestCase("Meine Adresse ist Musterstrasse fünf zwei vier null fünf Beispielwil.", Description = "52405 is a postal code too")]
    [TestCase("Meine Adresse ist Musterstrasse zwei tausend Beispielwil.", Description = "2000, no house number")]
    [TestCase("Meine Adresse ist Musterstrasse zwei hundert dreitausend Beispielwil.")]
    [TestCase("Meine Adresse ist Musterstrasse hundert zwei dreitausend Beispielwil.")]
    [TestCase("Meine Adresse ist Musterstrasse vierundzwanzig fünfzig Beispielwil.", Description = "2450, no house number")]
    [TestCase("Meine Adresse ist Musterstrasse zweitausendvierhundertfünf Beispielwil.", Description = "No house number")]
    [TestCase("Musterstrasse 2405 Beispielwil")]
    [TestCase("Musterstrasse 382405 Beispielwil")]
    [TestCase("Musterstrasse 12-14, 1234 Beispielwil")]
    [TestCase("Musterstrasse 12/3, 1234 Beispielwil")]
    [TestCase("Musterstrasse 0, 1234 Beispielwil")]
    [TestCase("Musterstrasse, 1234 Beispielwil")]
    [TestCase("Am Musterweg 7, 1234 Beispielwil", Description = "«Am» may belong to the name or not")]
    [TestCase("Ich wohne im Musterhaus 7 in Beispielwil")]
    [TestCase("Im Haus 7, 1234 Beispielwil")]
    [TestCase("Ich wohne an der Alten Musterstrasse 7 in Beispielwil", Description = "The name without «an der» is another word")]
    [TestCase("Im Moment 3 Monate in Beispielwil")]
    [TestCase("Ich wohne nicht an der Musterstrasse 7.")]
    [TestCase("Kennst du die Musterstrasse 7?")]
    [TestCase("Ich arbeite an der Musterstrasse 7.")]
    [TestCase("Meine Mutter wohnt an der Musterstrasse 7.")]
    [TestCase("Früher wohnte ich an der Musterstrasse 7.")]
    [TestCase("Musterstrasse 7 oder Musterweg 9")]
    public void In_doubt_there_is_no_street(string answer)
    {
        Read(Assistant(TownQuestion), Owner(answer)).Street.ShouldBeNull();
    }

    [Test]
    public void A_sentence_about_living_there_counts_without_the_question()
    {
        Read(Owner("Ich wohne an der Musterstrasse 7. Kannst du mir helfen?")).Street.ShouldBe("Musterstrasse 7");
        Read(Owner("Musterstrasse 7 ist gesperrt.")).Street.ShouldBeNull();
        Read(Owner("Schreib einen Brief an die Musterstrasse 7.")).Street.ShouldBeNull();
    }

    [TestCase("Nein, Musterweg 9.")]
    [TestCase("Nein, Nummer 9.")]
    [TestCase("Nein, 9.")]
    [TestCase("Die Hausnummer ist falsch.")]
    [TestCase("Ich wohne am Musterweg 9.")]
    [TestCase("Nicht Musterstrasse 7.")]
    [TestCase("Ich bin umgezogen.")]
    [TestCase("Die Hausnummer ist 21.")]
    [TestCase("Hausnummer einundzwanzig.")]
    [TestCase("21 ist die Hausnummer.")]
    [TestCase("Nummer 7a.")]
    [TestCase("21")]
    [TestCase("Die Strasse heisst Lindenweg.")]
    [TestCase("Also Lindenweg.")]
    [TestCase("Ich wohne am Lindenweg in Beispielwil.")]
    [TestCase("Am Lindenweg 9")]
    [TestCase("Muster Gasse 9")]
    [TestCase("An der Musterstrasse 9, bei der Kirche")]
    [TestCase("Rue de la Gare")]
    [TestCase("Jetzt wohne ich am Lindenweg 9.")]
    [TestCase("Wir wohnen am Lindenweg 9.")]
    [TestCase("Meine neue Adresse ist Lindenweg 9.")]
    [TestCase("Ich bin an den Lindenweg gezogen.")]
    [TestCase("Seit Mai wohne ich am Lindenweg 9, 1234 Beispielwil.")]
    [TestCase("Jetzt wohne ich an der Musterstrasse 9.")]
    [TestCase("Wohnst du auch am Lindenweg?")]
    [TestCase("Ich spaziere gern am Lindenweg.", Description = "Any other street counts, whatever is said about it")]
    [TestCase("Ich arbeite und wohne jetzt am Lindenweg 9.")]
    [TestCase("Ich arbeite im Homeoffice am Lindenweg 9.")]
    [TestCase("Mein Büro ist am Werkplatz 3. Jetzt wohne ich am Lindenweg 9.")]
    [TestCase("Ich bin arbeitslos und am Lindenweg 9.")]
    [TestCase("I work and live at Via Roma 9 now.")]
    [TestCase("Jetzt wohne ich im Grund 4.")]
    [TestCase("Jetzt wohne ich im Grund 7.")]
    [TestCase("Jetzt wohne ich im Grund vier.")]
    [TestCase("Ich wohne jetzt im Grund 4, 1234 Beispielwil.")]
    [TestCase("Jetzt wohne ich im Dorf 12.")]
    [TestCase("Meine neue Adresse ist Bachtelen 3.")]
    [TestCase("Jetzt wohne ich an der Alte Musterstrasse 7.")]
    public void A_later_word_against_it_empties_the_street(string later)
    {
        RunMessageView[] messages = [Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil"), Assistant("Gut."), Owner(later)];

        AboutMePrefillReader.Read(messages, [], AboutMePrefill.Empty).Street.ShouldBeNull();
    }

    [TestCase("Und ich koche gern.")]
    [TestCase("Ich wohne seit 20 Jahren hier.")]
    [TestCase("Ich wohne in Beispielwil, 1234 ist die Postleitzahl.")]
    [TestCase("Ich wohne in Beispielwil 1234.")]
    [TestCase("Ich wohne in Beispielwil zwölf vierunddreissig.")]
    [TestCase("Wir vier wohnen gern hier.")]
    [TestCase("Meine Adresse hat die Hausnummer 7.")]
    [TestCase("Meine Kinder gehen im Schulhaus Grund 4 zur Schule.")]
    [TestCase("Ich arbeite am Werkplatz 3.")]
    [TestCase("Mein Büro ist an der Musterstrasse 9.")]
    [TestCase("Die Firma ist am Werkplatz 3, 1234 Beispielwil.")]
    [TestCase("I work at Via Roma 9.")]
    [TestCase("Je travaille à la Rue de la Gare 3.")]
    [TestCase("Lavoro in Via Roma 9.")]
    [TestCase("Ja, an der Musterstrasse 7 in Beispielwil.")]
    [TestCase("An der Musterstrasse wohne ich gern.")]
    [TestCase("Die Strasse ist laut.")]
    [TestCase("Ich wohne an der Musterstrasse 7.")]
    [TestCase("Die Hausnummer ist 7.")]
    [TestCase("Die Hausnummer ist sieben.")]
    [TestCase("Musterstraße, genau.")]
    [TestCase("Gärtnerin")]
    public void A_later_word_about_something_else_leaves_it(string later)
    {
        RunMessageView[] messages = [Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil"), Assistant("Gut."), Owner(later)];

        AboutMePrefillReader.Read(messages, [], AboutMePrefill.Empty).Street.ShouldBe("Musterstrasse 7");
    }

    [Test]
    public void Another_number_in_the_same_message_empties_it_too() =>
        Read(Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil. Die Hausnummer ist 21.")).Street.ShouldBeNull();

    [TestCase("Musterstrasse zwölf a", "Musterstrasse 12a")]
    [TestCase("Musterstrasse 12 a", "Musterstrasse 12a")]
    public void The_same_number_said_again_in_words_or_digits_leaves_it(string again, string street)
    {
        foreach (var first in new[] { "Musterstrasse zwölf a, 1234 Beispielwil", "Musterstrasse 12a, 1234 Beispielwil" })
        {
            Read(Assistant(TownQuestion), Owner(first), Assistant("Gut."), Owner($"Ja, {again}.")).Street.ShouldBe(street);
        }
    }

    [Test]
    public void The_work_place_in_the_same_message_leaves_it() =>
        Read(Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil. Ich arbeite am Werkplatz 3.")).Street.ShouldBe("Musterstrasse 7");

    [Test]
    public void Another_street_in_the_same_message_empties_it_too() =>
        Read(Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil. Nein, Lindenweg 9.")).Street.ShouldBeNull();

    [Test]
    public void A_street_never_stands_beside_another_town()
    {
        var model = AboutMePrefill.Empty with { HomeTown = "Musterdorf" };

        AboutMePrefillReader.Read(
            [Assistant(TownQuestion), Owner("Musterstrasse 7, 1234 Beispielwil"), Assistant("Gut."), Owner("Jetzt Musterdorf")], [], model)
            .Street.ShouldBeNull();
    }

    [Test]
    public void Neither_pasted_text_nor_the_words_of_Ratio_give_a_street()
    {
        const string address = "Meine Adresse ist Musterstrasse 7, 1234 Beispielwil.";
        var pasted = new RunMessageView(RunMessageRole.Owner, address, [new MessageSegment(MessageSegmentKind.Pasted, address)]);

        Read(Assistant(TownQuestion), pasted).Street.ShouldBeNull();
        Read(Assistant(address + " " + TownQuestion), Owner("Ja")).Street.ShouldBeNull();
    }

    [Test]
    public void The_street_goes_with_the_town_the_house_holds()
    {
        var prefill = AboutMePrefill.Empty with { Street = "Musterstrasse 7", HomeTown = "Beispielwil" };

        AboutMeOffer.Fitting(prefill, Held("Beispielwil")).Street.ShouldBe("Musterstrasse 7");
        AboutMeOffer.Fitting(prefill, Held("Musterdorf")).Street.ShouldBeNull();
        AboutMeOffer.Adds(AboutMePrefill.Empty with { Street = "Musterstrasse 7" }, Held("Beispielwil")).ShouldBeFalse();
    }

    private static AboutMeDetails Held(string town) => new(new Dictionary<AboutMeKind, IReadOnlyList<string>> { [AboutMeKind.HomeTown] = [town] }, false);

    private static AboutMePrefill Read(params RunMessageView[] messages) => AboutMePrefillReader.Read(messages, []);

    private static RunMessageView Owner(string text) => new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
