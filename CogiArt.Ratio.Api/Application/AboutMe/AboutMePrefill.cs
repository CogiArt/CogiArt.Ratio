// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// What Ratio suggests for «About me» from one conversation, in the form the card takes; null where the owner's words do not say it
/// clearly. Street and phone number are no part of it.
/// </summary>
public sealed record AboutMePrefill(string? CallName, string? AddressForm, string? Gender, string? PostalCode, string? HomeTown, string? Country)
{
    public static AboutMePrefill Empty { get; } = new(null, null, null, null, null, null);
}
