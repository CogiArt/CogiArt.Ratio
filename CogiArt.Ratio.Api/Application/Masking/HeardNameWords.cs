// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace CogiArt.Ratio.Api.Application.Masking;

/// <summary>
/// The words <see cref="HeardOwnerValues"/> tells from a name. A trade that is also a common family name (Koch, Weber, Schneider) is
/// left out on purpose.
/// </summary>
internal static class HeardNameWords
{
    /// <summary>A state or a trade behind «I am …».</summary>
    internal static readonly FrozenSet<string> States = Set(
        "Rentner", "Rentnerin", "Pensionär", "Pensionärin", "Pensionist", "Pensionistin", "Student", "Studentin", "Studierender", "Lehrer", "Lehrerin",
        "Schüler", "Schülerin", "Lehrling", "Lernender", "Lernende", "Schreiner", "Schreinerin", "Tischler", "Elektriker", "Elektrikerin", "Mechaniker", "Informatiker",
        "Informatikerin", "Programmierer", "Entwickler", "Entwicklerin", "Arzt", "Ärztin", "Pfleger", "Pflegerin", "Pflegefachfrau", "Pflegefachmann",
        "Krankenschwester", "Anwalt", "Anwältin", "Jurist", "Juristin", "Ingenieur", "Ingenieurin", "Architekt", "Architektin", "Buchhalter", "Buchhalterin", "Verkäufer",
        "Verkäuferin", "Unternehmer", "Unternehmerin", "Selbständig", "Selbstständig", "Selbständiger", "Angestellter", "Angestellte", "Beamter", "Beamtin", "Hausfrau",
        "Hausmann", "Mutter", "Vater", "Mann", "Single", "Ledig", "Verheiratet", "Geschieden", "Witwe", "Witwer", "Vegetarier", "Vegetarierin", "Veganer", "Veganerin",
        "Arbeitslos", "Krank", "Müde", "Fertig", "Neu", "Chef", "Chefin", "Schweizer", "Schweizerin", "Deutscher", "Deutsche", "Österreicher", "Österreicherin",
        "Retired", "Teacher", "Engineer", "Developer", "Nurse", "Doctor", "Married", "Divorced", "Swiss", "German", "Austrian", "Italian", "French", "British", "American",
        "Retraité", "Retraitée", "Étudiant", "Étudiante", "Professeur", "Suisse", "Allemand", "Allemande", "Français", "Française", "Italien", "Italienne",
        "Pensionato", "Pensionata", "Studente", "Studentessa", "Insegnante", "Svizzero", "Svizzera", "Tedesco", "Tedesca", "Italiano", "Italiana");

    /// <summary>Words that stand behind an introduction and are no name when written small.</summary>
    internal static readonly FrozenSet<string> NeverSmall = Set(
        "so", "anders", "nicht", "nie", "das", "auch", "immer", "noch", "genau", "richtig", "falsch", "genauso", "gleich", "morgen", "nachher", "gar", "eh", "schon",
        "not", "that", "it", "later", "back", "different", "never", "skip", "next", "comme", "pas", "ainsi", "jamais", "plus", "così", "non", "mai", "dopo");

    /// <summary>Names that are everyday words too: these count with a capital only.</summary>
    internal static readonly FrozenSet<string> Everyday = Set(
        "frei", "will", "klein", "gross", "groß", "lang", "kurz", "jung", "alt", "schön", "rot", "schwarz", "weiss", "weiß", "braun", "grün", "blau", "stark", "ernst",
        "reich", "sommer", "winter", "sonntag", "freitag", "may", "mark", "bill", "art", "rich", "hope", "grace", "rose", "young", "long", "brown", "black", "white",
        "petit", "grand", "blanc", "noir", "roux", "blanche", "bianco", "bianca", "rosso", "bello", "bella", "felice", "grande", "vera", "chiara", "rosa", "luce");

    private static FrozenSet<string> Set(params string[] words) => words.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}
