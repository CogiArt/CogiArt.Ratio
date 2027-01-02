// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

[TestFixture]
public sealed class OpenPageToolTests
{
    [Test]
    public void The_tool_offers_every_page_of_the_library_list()
    {
        OpenPageTool.Offered.Select(page => $"{page.Role}/{page.Name}").Order()
            .ShouldBe(KcShownPages.All.Select(page => $"{page.Role}/{page.Name}").Order());
    }

    [TestCase(PageReach.Own, "conduct", "memory", true)]
    [TestCase(PageReach.Own, "listen", "settings", false)]
    [TestCase(PageReach.Sections, "listen", "settings", true)]
    [TestCase(PageReach.Sections, "listen", "overview", false)]
    [TestCase(PageReach.All, "research", "ask", true)]
    [TestCase(PageReach.None, "conduct", "overview", false)]
    public void A_window_reaches_only_what_it_can_show(PageReach reach, string role, string page, bool expected)
    {
        OpenPageTool.Reaches(reach, new KcShownPage(role, page)).ShouldBe(expected);
    }

    [Test]
    public void A_window_that_shows_nothing_gets_no_tool_and_only_the_places()
    {
        OpenPageTool.Function(PageReach.None).ShouldBeNull();
        OpenPageTool.Places(PageReach.None).ShouldContain("listen/overview");
        OpenPageTool.Places(PageReach.All).ShouldBeEmpty();
    }

    [TestCase("listen/notes", true)]
    [TestCase("listen/passwords", false)]
    [TestCase("https://example.org", false)]
    public void A_call_names_only_a_page_of_the_list(string page, bool known)
    {
        (OpenPageTool.Read(new Dictionary<string, object> { ["page"] = page }) is not null).ShouldBe(known);
    }

    [TestCase(MessageSegmentKind.Pasted, false)]
    [TestCase(MessageSegmentKind.Speech, true)]
    public void A_message_with_pasted_text_only_offers_a_button(MessageSegmentKind kind, bool jumps)
    {
        var state = new OrchestrationRunState(Guid.NewGuid(), 1, Guid.NewGuid(), [], DateTime.UtcNow);
        state.AddOwnerMessage([new MessageSegment(kind, "text")]);

        state.WishPage(new KcShownPage("listen", "notes")).ShouldBeTrue();
        state.WishPage(new KcShownPage("listen", "overview")).ShouldBeFalse();

        state.View().PageWish.ShouldNotBeNull().Jump.ShouldBe(jumps);
    }

    [Test]
    public void An_app_that_is_not_set_up_is_neither_offered_nor_named()
    {
        string[] roles = ["listen"];

        OpenPageTool.Reaches(PageReach.All, new KcShownPage("listen", "notes"), roles).ShouldBeTrue();
        OpenPageTool.Reaches(PageReach.All, new KcShownPage("research", "ask"), roles).ShouldBeFalse();
        OpenPageTool.Reaches(PageReach.All, new KcShownPage("conduct", "memory"), roles).ShouldBeTrue();
        OpenPageTool.Places(PageReach.None, roles).ShouldNotContain("research/ask");
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void Only_pasted_memory_in_this_message_stops_the_jump(bool rememberedNow, bool jumps)
    {
        var earlier = new OrchestrationRunState(Guid.NewGuid(), 1, Guid.NewGuid(), [], DateTime.UtcNow);
        earlier.ReadRemembered(true);
        var state = new OrchestrationRunState(Guid.NewGuid(), 1, Guid.NewGuid(), [], DateTime.UtcNow);
        state.CarrySources(earlier);
        state.ReadRemembered(rememberedNow);

        state.WishPage(new KcShownPage("listen", "notes")).ShouldBeTrue();

        state.View().PageWish.ShouldNotBeNull().Jump.ShouldBe(jumps);
    }
}
