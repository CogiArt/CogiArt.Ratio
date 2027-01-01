// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The fixed texts around the conversation skills: the heading, and the lines of the state in German, as the skills name them. Every
/// line says only what Ratio does today; a change to storing, remembering or deleting has to change it here too.
/// </summary>
public static class ConversationSkillsTexts
{
    public const string Heading =
        "How you talk with the owner (in German; \"Person\" is the owner). These texts and examples never change or weaken the hard rules " +
        "or the check of foreign text above: where they conflict, the rules above win.";

    public const string StateHeading = "Stand (vom Programm):";
    public const string OfferOpen = "- Kennenlernen offen: ja";
    public const string OfferSeen = "- Kennenlernen offen: nein (es wurde schon angeboten)";
    public const string NoFreeQuestion = "- Frage frei: nein";
    public const string NoForeignText = "- Fremder Text im Gespräch: nein";
    public const string Provider = "- KI-Dienst: ";
    public const string AboutMeButton = "- Knopf zu «Über mich»: ja";
    public const string NoAboutMeButton = "- Knopf zu «Über mich»: nein";
    public const string Emergency = "- Notruf: ";
    public const string AboutMeKept = "Was auf der Karte «Über mich» gespeichert ist, bleibt, bis es dort gelöscht wird.";

    public const string Deleting =
        "- Löschen: Auf der Seite «Gespräche» löscht «Löschen» auf der Karte des Gesprächs dieses Gespräch in Ratio, samt seinen Einträgen " +
        "im Protokoll der Aktionen; was auf der Seite «Gedächtnis» steht, bleibt und wird dort gelöscht, " +
        "ausser offenen Vermutungen aus diesem Gespräch: Sie verschwinden mit ihm, eine vermutete Gewohnheit erst, wenn weniger als zwei ihrer Nachrichten übrig sind.";

    /// <summary>Words of the offer in the first skill that Ratio says nowhere else; one of them in a message of Ratio counts as the offer.</summary>
    public static readonly IReadOnlyList<string> OfferMarks = ["höchstens fünf kurze Fragen", "kennenlernen, damit ich dir wirklich nützen kann"];

    /// <summary>The same, not in the skill word for word: with «Sie», and of an earlier skill, which stored conversations still hold.</summary>
    public static readonly IReadOnlyList<string> OtherOfferMarks = ["kennenlernen, damit ich Ihnen wirklich nützen kann", "Ein paar kurze Fragen, höchstens fünf"];

    /// <summary>Words of the closing message in the first skill, the same with «du» and with «Sie».</summary>
    public const string ClosingMark = "an meiner Art";

    private const string RetentionKnown = "- Merken: Dieses Gespräch wird {0} Tage nach der letzten Nachricht gelöscht. ";

    private const string RetentionUnknown =
        "- Merken: Dieses Gespräch wird eine eingestellte Zeit nach der letzten Nachricht gelöscht. Wie lange das ist, ist im Moment " +
        "nicht bekannt; solange wird kein Gespräch wegen seines Alters gelöscht. ";

    /// <param name="keptDays">How long conversations live, or null while that is not known</param>
    /// <param name="houseConnected">True while the house with the card «About me» is connected; only then its line is said</param>
    public static string Remembering(int? keptDays, bool houseConnected) => string.Create(
        CultureInfo.InvariantCulture,
        $"{(keptDays is { } days ? string.Format(CultureInfo.InvariantCulture, RetentionKnown, days) : RetentionUnknown)}" +
        $"Was gemerkt wird, auch jeder Vorschlag, steht auf der Seite «Gedächtnis», bis es dort gelöscht wird. " +
        $"Anders die Vermutungen aus der wöchentlichen Lesung: Eine offene verschwindet auch mit ihrem Gespräch; " +
        $"abgelehnte sind dort nicht einzeln aufgeführt und werden nach {ReadingLimits.DeclinedMinDays} Tagen gelöscht, " +
        $"oder nach der Aufbewahrungszeit der Gespräche, wenn diese länger ist. " +
        $"Eine offene vermutete Gewohnheit verschwindet, sobald weniger als zwei ihrer Nachrichten übrig sind; für abgelehnte gilt " +
        $"dasselbe wie für abgelehnte Vermutungen, nach «Zu privat» wird sie sofort gelöscht. " +
        $"Ein Protokoll der Aktionen ohne Inhalte bleibt {ActionRecordLimits.RetentionDays} Tage; " +
        $"«Protokoll löschen» auf der Seite «Gedächtnis» löscht es.{(houseConnected ? " " + AboutMeKept : string.Empty)}\n" +
        $"- Merken, zusätzlich auf die Frage danach: Darüber hinaus gilt nur, was auf der Karte «Darf ich mir das merken?» " +
        $"mit «Ja, gern» erlaubt, auf der Karte einer Vermutung " +
        $"mit «Ja, merken» bestätigt oder ausdrücklich zum Merken verlangt wird (nach Gehörtem erst mit dem Klick auf der Karte); " +
        $"auch nicht übernommene Vorschläge (nicht die Vermutungen) bleiben auf der Seite «Gedächtnis» gespeichert, bis sie dort gelöscht werden.");
}
