// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Whether the card at the end of a conversation is worth showing: the pre-fill has a value for a field «About me» holds nothing in.
/// The postal code is not looked at, since Ratio never reads the stored one.
/// </summary>
public static class AboutMeOffer
{
    /// <summary>A postal code goes with a town: it is suggested only while the house holds no town or the same one.</summary>
    /// <param name="prefill">What the conversation says</param>
    /// <param name="details">What the house holds</param>
    public static AboutMePrefill Fitting(AboutMePrefill prefill, AboutMeDetails details)
    {
        var town = details.Of(AboutMeKind.HomeTown);
        var fits = !details.Unreachable && (town is null || string.Equals(town, prefill.HomeTown, StringComparison.OrdinalIgnoreCase));
        return fits ? prefill : prefill with { PostalCode = null };
    }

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
