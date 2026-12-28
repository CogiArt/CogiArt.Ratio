// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Which of the owner's details Ratio asks the house for, and with that which may reach its model. Street, postal code and phone are
/// never among them. Birth year, marital status and children are asked for only when <see cref="FamilyDetailsToAi"/> is on.
/// </summary>
public static class RatioAboutMe
{
    public const bool FamilyDetailsToAi = false;

    private static readonly AboutMeKind[] Always =
    [
        AboutMeKind.CallName, AboutMeKind.AddressForm, AboutMeKind.Gender, AboutMeKind.Occupation, AboutMeKind.Hobby,
        AboutMeKind.Interest, AboutMeKind.Other, AboutMeKind.HomeTown, AboutMeKind.Country, AboutMeKind.WorkPlace,
    ];

    private static readonly AboutMeKind[] Family = [AboutMeKind.BirthYear, AboutMeKind.MaritalStatus, AboutMeKind.Child];

    public static IReadOnlyList<AboutMeKind> Requested => Kinds(FamilyDetailsToAi);

    /// <param name="familyDetails">Whether birth year, marital status and children are asked for</param>
    public static IReadOnlyList<AboutMeKind> Kinds(bool familyDetails) => familyDetails ? [.. Always, .. Family] : Always;
}
