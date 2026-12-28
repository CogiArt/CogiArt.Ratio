// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Ratio's own code (not the library's) never names the kinds that no model may get (street, postal code, phone) and never takes all kinds at once.
/// </summary>
[TestFixture]
public class AboutMeKindsGuardTests
{
    private static readonly string[] Forbidden =
    [
        "AboutMeKind.Street", "AboutMeKind.PostalCode", "AboutMeKind.Phone", "AboutMeKinds.All", "Enum.GetValues<AboutMeKind>",
        "typeof(AboutMeKind)", "(AboutMeKind)", "AboutMeKinds.Parse",
    ];

    [Test]
    public void The_api_names_no_kind_that_no_model_may_get() => SourceTokenScan.ScanApi(Forbidden, ["../common/"]).ShouldBeEmpty();
}
