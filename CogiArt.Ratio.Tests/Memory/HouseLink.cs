// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Ratio.Tests.Integration;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>Stores an active link of this app. An active link alone is no house: only the pairing on one server is.</summary>
internal static class HouseLink
{
    internal static async Task AddAsync(bool paired)
    {
        var link = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.Add(new AppLinkSource
        {
            Id = AppLinkSource.SingleId, SourceName = "Test source", State = AppLinkLinkState.Active, LinkId = link, SameServerLinkId = paired ? link : null,
        });
        await context.SaveChangesAsync();
    }
}
