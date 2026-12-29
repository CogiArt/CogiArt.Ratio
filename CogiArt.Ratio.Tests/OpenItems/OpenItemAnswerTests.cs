// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>What Ratio's own code reads out of the answers of Dictor and Auditus; whatever is not whole or not known ends no line.</summary>
[TestFixture]
public class OpenItemAnswerTests
{
    private const string Web = "http://127.0.0.1:5090";
    private static readonly Guid Id = Guid.Parse("0b6f1c52-5d0f-4c1c-9b57-2f3f0f6f1a01");

    [TestCase("Open", "AwaitingRelease", SourceEntryState.Open, OpenItemKind.DraftWaiting)]
    [TestCase("AwaitingAnswer", null, SourceEntryState.Open, OpenItemKind.QuestionWaiting)]
    [TestCase("AwaitingAnswer", "Discarded", SourceEntryState.Open, OpenItemKind.QuestionWaiting)]
    [TestCase("Released", "Released", SourceEntryState.Ended, OpenItemKind.DraftWaiting)]
    [TestCase("Open", "Released", SourceEntryState.Ended, OpenItemKind.DraftWaiting)]
    [TestCase("Open", "Discarded", SourceEntryState.Ended, OpenItemKind.DraftWaiting)]
    [TestCase("Open", "Superseded", SourceEntryState.Unclear, OpenItemKind.DraftWaiting)]
    [TestCase("Open", null, SourceEntryState.Unclear, OpenItemKind.DraftWaiting)]
    [TestCase("Something new", "Something new", SourceEntryState.Unclear, OpenItemKind.DraftWaiting)]
    [TestCase("Something new", "Released", SourceEntryState.Unclear, OpenItemKind.DraftWaiting)]
    [TestCase("Something new", "Discarded", SourceEntryState.Unclear, OpenItemKind.DraftWaiting)]
    public void An_order_is_open_ended_or_unclear(string state, string? draft, SourceEntryState expected, OpenItemKind kind)
    {
        var entry = DictorOrders.Read(OpenItemSamples.Result(new JsonArray(OpenItemSamples.Order(Id, state, draft))), Web)!.ShouldHaveSingleItem();

        (entry.State, entry.Kind, entry.ExternalId).ShouldBe((expected, kind, Id));
        entry.Link.ShouldBe(Web + "/orders/" + Id);
    }

    [TestCase("Open", SourceEntryState.Open)]
    [TestCase("Done", SourceEntryState.Ended)]
    [TestCase("SteppedBack", SourceEntryState.Ended)]
    [TestCase("Something new", SourceEntryState.Unclear)]
    public void A_note_is_open_ended_or_unclear(string state, SourceEntryState expected)
    {
        var read = AuditusNotes.ReadList(OpenItemSamples.Result(OpenItemSamples.Notes(false, OpenItemSamples.Note(Id, state, deadline: "2027-01-05"))), 10);

        var entry = read!.Value.Entries.ShouldHaveSingleItem();
        (entry.State, entry.Title, entry.Detail, entry.DueOn, entry.Link)
            .ShouldBe((expected, "Reply to the offer", "Answer", new DateOnly(2027, 1, 5), null));
        read.Value.HasMore.ShouldBeFalse();
    }

    [Test]
    public void One_unreadable_entry_makes_the_whole_list_unread()
    {
        var broken = OpenItemSamples.Order(Id, "Open", "Released");
        broken.Remove("orderId");

        DictorOrders.Read(OpenItemSamples.Result(new JsonArray(OpenItemSamples.Order(Id, "Open", "Released"), broken)), Web).ShouldBeNull();
        AuditusNotes.ReadList(OpenItemSamples.Result(OpenItemSamples.Notes(false, OpenItemSamples.Note(Id), new JsonObject())), 10).ShouldBeNull();
    }

    [Test]
    public void A_list_with_an_entry_twice_or_with_more_than_asked_for_is_not_read()
    {
        DictorOrders.Read(
            OpenItemSamples.Result(new JsonArray(OpenItemSamples.Order(Id, "Open", "AwaitingRelease"), OpenItemSamples.Order(Id, "Open", "Released"))), Web)
            .ShouldBeNull();
        var notes = OpenItemSamples.Notes(false, OpenItemSamples.Note(Id), OpenItemSamples.Note(Guid.NewGuid()));
        AuditusNotes.ReadList(OpenItemSamples.Result(notes.DeepClone()), 1).ShouldBeNull();
        AuditusNotes.ReadList(OpenItemSamples.Result(notes), 2)!.Value.Entries.Count.ShouldBe(2);
    }

    [Test]
    public void A_long_text_is_never_cut_through_a_placeholder()
    {
        var note = OpenItemSamples.Note(Id, topic: new string('x', 192) + " NAME-0412 wrote");

        AuditusNotes.ReadOne(OpenItemSamples.Result(note), Id)!.Title.ShouldBe(new string('x', 192) + "…");
    }

    [Test]
    public void A_long_text_is_never_cut_through_a_character() =>
        AuditusNotes.ReadOne(OpenItemSamples.Result(OpenItemSamples.Note(Id, topic: new string('x', 198) + "😀😀😀")), Id)!
            .Title.ShouldBe(new string('x', 198) + "…");

    [Test]
    public void A_cut_failed_or_unwrapped_answer_counts_as_not_read()
    {
        var orders = new JsonArray(OpenItemSamples.Order(Id, "Released", "Released"));
        var whole = OpenItemSamples.Result(orders.DeepClone());

        DictorOrders.Read(OpenItemSamples.Result(orders.DeepClone(), maxChars: 200), Web).ShouldBeNull();
        DictorOrders.Read(whole with { Outcome = McpClientCallOutcome.ToolError }, Web).ShouldBeNull();
        DictorOrders.Read(new McpClientCallResult(McpClientCallOutcome.Timeout, null, null, string.Empty), Web).ShouldBeNull();
        whole.Content![McpClientResultFrame.IsErrorKey] = true;
        DictorOrders.Read(whole, Web).ShouldBeNull();
    }

    [Test]
    public void The_answer_about_another_note_is_no_answer() =>
        AuditusNotes.ReadOne(OpenItemSamples.Result(OpenItemSamples.Note(Guid.NewGuid(), "Done")), Id).ShouldBeNull();

    [Test]
    public void A_text_is_one_short_line()
    {
        var note = OpenItemSamples.Note(Id, topic: "First\nsecond\u202e " + new string('x', 500));

        var title = AuditusNotes.ReadOne(OpenItemSamples.Result(note), Id)!.Title!;

        title.Length.ShouldBeLessThanOrEqualTo(OpenItemLimits.TextMaxChars);
        title.ShouldNotContain('\n');
        title.ShouldNotContain('\u202e');
    }
}
