// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// What Ratio suggests for «About me» from one conversation, in the form the card takes; null where the owner's words do not say it
/// clearly. Street and phone number are no part of it. Occupation, pastimes, subjects and work place hold the owner's own words,
/// several parts divided by commas.
/// </summary>
public sealed record AboutMePrefill(string? CallName, string? AddressForm, string? Gender, string? PostalCode, string? HomeTown, string? Country,
    string? Occupation = null, string? Hobby = null, string? Interest = null, string? WorkPlace = null)
{
    public static AboutMePrefill Empty { get; } = new(null, null, null, null, null, null);

    /// <summary>Every field has a value: nothing is left to ask a model for.</summary>
    [JsonIgnore]
    public bool IsComplete => CallName is not null && AddressForm is not null && Gender is not null && PostalCode is not null && HomeTown is not null && Country is not null
        && Occupation is not null && Hobby is not null && Interest is not null && WorkPlace is not null;
}
