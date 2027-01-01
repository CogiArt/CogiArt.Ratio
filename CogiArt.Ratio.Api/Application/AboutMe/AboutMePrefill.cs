// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// What Ratio suggests for «About me» from one conversation, in the form the card takes; null where the owner's words do not say it
/// clearly. The phone number is no part of it; the street, the first and the last name are read by code alone and only ever go to the card. Occupation, pastimes with subjects, and work place hold the owner's own words,
/// several parts divided by commas.
/// </summary>
/// <param name="StreetUnclear">True when the owner named a street of their own that is not suggested because it could not be read for sure, else null</param>
public sealed record AboutMePrefill(string? CallName, string? AddressForm, string? Gender, string? PostalCode, string? HomeTown, string? Country,
    string? Occupation = null, string? Hobby = null, string? WorkPlace = null,
    string? Street = null, string? FirstName = null, string? LastName = null, bool? StreetUnclear = null)
{
    public static AboutMePrefill Empty { get; } = new(null, null, null, null, null, null);
}
