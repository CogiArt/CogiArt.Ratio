// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Core;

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
    public const string OfferSeen = "- Kennenlernen offen: nein (das Angebot steht schon in diesem Gespräch)";
    public const string NoFreeQuestion = "- Frage frei: nein";
    public const string NoForeignText = "- Fremder Text im Gespräch: nein";
    public const string Provider = "- KI-Dienst: ";
    public const string Emergency = "- Notruf: ";

    public const string Deleting =
        "- Löschen: Auf der Seite «Gespräche» löscht «Löschen» auf der Karte des Gesprächs dieses Gespräch in Ratio; was auf der Seite " +
        "«Gedächtnis» steht, bleibt und wird dort gelöscht.";

    /// <summary>Words of the offer in the first skill; one of them in a message of Ratio counts as the offer.</summary>
    public static readonly IReadOnlyList<string> OfferMarks = ["höchstens fünf", "Darf ich fragen?"];

    public static readonly string Remembering = string.Create(
        CultureInfo.InvariantCulture,
        $"- Merken: Die Antworten gelten für dieses Gespräch; es wird {KcConversationRetention.Days} Tage nach der letzten Nachricht gelöscht. " +
        $"Vorschläge zum Merken erscheinen als Karte und stehen auf der Seite «Gedächtnis», bis sie dort gelöscht werden.\n" +
        $"- Merken, zusätzlich auf die Frage danach: Darüber hinaus gilt nur, was auf einer Karte «Soll Ratio sich das merken?» " +
        $"übernommen oder ausdrücklich zum Merken verlangt wird; " +
        $"auch nicht übernommene Vorschläge bleiben auf der Seite «Gedächtnis» gespeichert, bis sie dort gelöscht werden.");
}
