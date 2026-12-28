// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The fixed questions of <c>kennenlernen.md</c>: those whose answer belongs to a detail of «About me», and all by which Ratio is
/// seen to be still asking. A test holds both against the guide.
/// </summary>
public static class OnboardingQuestions
{
    public static IReadOnlyList<OnboardingQuestion> All { get; } =
    [
        new(AboutMeKind.AddressForm, "Ich sage du. Ist das recht?", "informal"),
        new(AboutMeKind.AddressForm, "Bleiben wir beim Sie, oder ist Du recht?"),
        new(AboutMeKind.CallName, "mit Vor- und Nachnamen"),
        new(AboutMeKind.Gender, "männlich, weiblich oder neutral"),
        new(AboutMeKind.HomeTown, "Postleitzahl, Ort und Land genügen"),
    ];

    // Asked after those or as a follow-up: their answers belong to no field, but the getting to know is not over.
    private static readonly string[] Further = ["Worauf soll ich achten", "Welcher Kanton?", "Welcher Bundesstaat?"];

    public static bool StillAsks(string message) =>
        All.Select(question => question.Fragment).Concat(Further).Any(fragment => message.Contains(fragment, StringComparison.Ordinal));
}
