// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// What Ratio suggests for «About me» from one conversation, in the form the card takes; null where the owner's words do not say it
/// clearly. The phone number is no part of it; the street is read by code alone and only ever goes to the card. Occupation, pastimes, subjects and work place hold the owner's own words,
/// several parts divided by commas.
/// </summary>
public sealed record AboutMePrefill(string? CallName, string? AddressForm, string? Gender, string? PostalCode, string? HomeTown, string? Country,
    string? Occupation = null, string? Hobby = null, string? Interest = null, string? WorkPlace = null,
    string? Street = null)
{
    public static AboutMePrefill Empty { get; } = new(null, null, null, null, null, null);
}
