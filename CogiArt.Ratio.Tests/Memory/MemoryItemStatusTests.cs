// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// An item whose status was never set is not active: the zero value of the status is not <see cref="MemoryItemStatus.Active"/>.
/// </summary>
[TestFixture]
public class MemoryItemStatusTests
{
    [Test]
    public void The_default_status_is_not_active()
    {
        default(MemoryItemStatus).ShouldNotBe(MemoryItemStatus.Active);
    }

    [Test]
    public void A_new_item_is_not_active()
    {
        new MemoryItem().Status.ShouldNotBe(MemoryItemStatus.Active);
    }
}
