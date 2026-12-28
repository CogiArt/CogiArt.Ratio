// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Whether "About me" of the house already holds what a fact about the owner would say: then the value of the house counts, the fact is
/// neither proposed nor sent with a run. An unreachable house holds nothing that is known.
/// </summary>
public static class AboutOwnerFields
{
    /// <param name="details">What the reader of the house gave</param>
    /// <param name="field">What the fact says, or null for a fact the house has no field for</param>
    public static bool AtHouse(AboutMeDetails details, AboutOwnerField? field) => field switch
    {
        AboutOwnerField.Name => details.Of(AboutMeKind.CallName) is not null,
        AboutOwnerField.Gender => details.Of(AboutMeKind.Gender) is not null,
        AboutOwnerField.Town => details.Of(AboutMeKind.HomeTown) is not null,
        AboutOwnerField.Country => details.Of(AboutMeKind.Country) is not null,
        _ => false,
    };
}
