// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The fixed questions of <c>kennenlernen.md</c>: those whose answer belongs to a detail of «About me», and all by which Ratio is
/// seen to be still asking. A test holds both against the guide. The questions of earlier guides stay: a stored conversation still
/// holds them.
/// </summary>
public static class OnboardingQuestions
{
    /// <summary>Those of today's guide.</summary>
    public static IReadOnlyList<OnboardingQuestion> Current { get; } =
    [
        new(AboutMeKind.CallName, "ie soll ich dich nennen?"),
        new(AboutMeKind.CallName, "ie darf ich Sie nennen?"),
        new(AboutMeKind.Gender, "männlich, weiblich oder neutral"),
        new(AboutMeKind.HomeTown, "Postleitzahl, Ort und Land genügen"),
        new(AboutMeKind.Occupation, "beruflich, oder was ha"),
        new(AboutMeKind.Hobby, "Zeit am liebsten?"),
    ];

    /// <summary>Those only earlier guides asked.</summary>
    public static IReadOnlyList<OnboardingQuestion> Earlier { get; } =
    [
        new(AboutMeKind.AddressForm, "Ich sage du. Ist das recht?", "informal"),
        new(AboutMeKind.AddressForm, "Bleiben wir beim Sie, oder ist Du recht?"),
        new(AboutMeKind.CallName, "mit Vor- und Nachnamen"),
    ];

    public static IReadOnlyList<OnboardingQuestion> All { get; } = [.. Current, .. Earlier];

    /// <summary>The words of the opening that say «du» and leave the other form to the person.</summary>
    public const string OpeningAddress = "Ich sage du; wenn dir Sie lieber ist, sag es.";

    /// <summary>The words with which Ratio stops asking after something hard.</summary>
    public const string Stopping = "Die Fragen lassen wir";

    // Asked after those or as a follow-up: their answers belong to no field, but the getting to know is not over.
    private static readonly string[] Further = ["Welcher Kanton?", "Welcher Bundesstaat?", "Worauf soll ich achten"];

    public static bool StillAsks(string message) =>
        All.Select(question => question.Fragment).Concat(Further).Any(fragment => message.Contains(fragment, StringComparison.Ordinal));
}
