// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Whether the card at the end of a conversation is worth showing: the pre-fill has a value for a field «About me» holds nothing in.
/// The postal code is not looked at, since Ratio never reads the stored one.
/// </summary>
public static class AboutMeOffer
{
    /// <param name="prefill">What the conversation says</param>
    /// <param name="details">What the house holds</param>
    public static bool Adds(AboutMePrefill prefill, AboutMeDetails details) => !details.Unreachable
        && new (string? Value, AboutMeKind Kind)[]
        {
            (prefill.CallName, AboutMeKind.CallName),
            (prefill.AddressForm, AboutMeKind.AddressForm),
            (prefill.Gender, AboutMeKind.Gender),
            (prefill.HomeTown, AboutMeKind.HomeTown),
            (prefill.Country, AboutMeKind.Country),
        }.Any(field => field.Value is not null && details.Of(field.Kind) is null);
}
