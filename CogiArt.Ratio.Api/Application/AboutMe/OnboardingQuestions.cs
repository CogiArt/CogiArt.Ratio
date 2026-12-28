// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The fixed questions of <c>kennenlernen.md</c> that ask for a detail of «About me»: each by the part that reads the same with «du»
/// and with «Sie». A test holds them against the guide.
/// </summary>
public static class OnboardingQuestions
{
    public static IReadOnlyList<OnboardingQuestion> All { get; } =
    [
        new(AboutMeKind.AddressForm, "Ich sage du. Ist das recht?"),
        new(AboutMeKind.AddressForm, "Bleiben wir beim Sie, oder ist Du recht?"),
        new(AboutMeKind.CallName, "mit Vor- und Nachnamen"),
        new(AboutMeKind.Gender, "männlich, weiblich oder neutral"),
        new(AboutMeKind.HomeTown, "Postleitzahl, Ort und Land genügen"),
    ];
}
