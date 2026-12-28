// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The block of the owner's details: which kinds Ratio asks for, that nothing else stands in it even when more is delivered, that an
/// unstated writing form asks for neutral language, and that the model is told not to ask for what stands there.
/// </summary>
[TestFixture]
public class OwnerDetailsBlockTests
{
    private static readonly AboutMeKind[] Always =
    [
        AboutMeKind.CallName, AboutMeKind.AddressForm, AboutMeKind.Gender, AboutMeKind.Occupation, AboutMeKind.Hobby,
        AboutMeKind.Interest, AboutMeKind.Other, AboutMeKind.HomeTown, AboutMeKind.Country, AboutMeKind.WorkPlace,
    ];

    [Test]
    public void Details_that_could_not_be_read_leave_no_word_about_them()
    {
        var details = new AboutMeDetails(
            new Dictionary<AboutMeKind, IReadOnlyList<string>> { [AboutMeKind.CallName] = ["Sample"] }, unreachable: true);

        OwnerDetailsBlock.Build(details, RatioAboutMe.Requested).ShouldBeEmpty();
    }

    [Test]
    public void The_switch_for_family_details_is_off()
    {
        RatioAboutMe.FamilyDetailsToAi.ShouldBeFalse();
        RatioAboutMe.Requested.ShouldBe(RatioAboutMe.Kinds(false));
    }

    [Test]
    public void Ratio_asks_for_the_listed_kinds_and_for_family_details_only_with_the_switch()
    {
        RatioAboutMe.Kinds(false).ShouldBe(Always, ignoreOrder: true);
        RatioAboutMe.Kinds(true).ShouldBe([.. Always, .. EveryDetailReader.Family], ignoreOrder: true);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Only_the_asked_kinds_stand_in_the_block_even_when_more_is_delivered(bool familyDetails)
    {
        var kinds = RatioAboutMe.Kinds(familyDetails);

        var block = OwnerDetailsBlock.Build(EveryDetailReader.All, kinds);

        block.ShouldContain(AboutMePrompt.FormalSentence);
        foreach (var kind in AboutMeKinds.All.Where(kind => kind != AboutMeKind.AddressForm))
        {
            block.Contains(EveryDetailReader.Marker(kind), StringComparison.Ordinal).ShouldBe(kinds.Contains(kind), kind.ToString());
        }

        block.ShouldContain(OrchestrationTexts.NeverAskForDetails);
    }

    [Test]
    public void Without_any_detail_the_language_about_the_owner_stays_neutral_and_no_frame_stands_there()
    {
        var block = OwnerDetailsBlock.Build(AboutMeDetails.Empty, RatioAboutMe.Requested);

        block.ShouldBe(AboutMePrompt.NeutralGenderSentence);
    }
}
