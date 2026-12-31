// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A view gives the link to a draft only while the connection it was written through is still stored, accepted as Dictor and at the
/// same address, else the note only says where to look; notes without a link always stay.
/// </summary>
[TestFixture]
public class DraftNotesTests
{
    private const string Address = "http://127.0.0.1:5090/mcp";

    private static readonly Guid ConnectionId = Guid.Parse("6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b");

    private static readonly DraftNoteView Ready = new(
        DraftNoteKind.Ready, "http://127.0.0.1:5090/orders/x", new AppTarget(ConnectionId, RatioKnownApps.DictorServerName, Address, "http://127.0.0.1:5090"));

    [Test]
    public void The_link_stays_while_the_connection_is_unchanged()
    {
        DraftNotes.Current([Ready], [Connection()]).ShouldBe([Ready]);
    }

    [Test]
    public void The_link_goes_with_the_connection_its_acceptance_or_its_address_and_the_sentence_stays()
    {
        DraftNoteView[] sentence = [new(DraftNoteKind.LookInDictor, null)];

        DraftNotes.Current([Ready], []).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection() with { Id = Guid.NewGuid() }]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection(accepted: null)]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection(accepted: "another-app")]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection() with { ServerChanged = true }]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection() with { MadeBySetup = false }]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection() with { Key = "typed-in" }]).ShouldBe(sentence);
        DraftNotes.Current([Ready], [Connection() with { BaseUrl = "http://127.0.0.1:5091/mcp" }]).ShouldBe(sentence);
    }

    [Test]
    public void Two_notes_that_lose_their_link_are_one_sentence()
    {
        var other = Ready with { Url = "http://127.0.0.1:5090/orders/y" };

        DraftNotes.Current([Ready, other], []).ShouldBe([new DraftNoteView(DraftNoteKind.LookInDictor, null)]);
    }

    [Test]
    public void A_question_back_that_loses_its_link_stays_a_question_back()
    {
        var asked = Ready with { Kind = DraftNoteKind.AskedBack };

        DraftNotes.Current([asked], [Connection()]).ShouldBe([asked]);
        DraftNotes.Current([asked], []).ShouldBe([new DraftNoteView(DraftNoteKind.AskedBack, null)]);
    }

    [Test]
    public void Notes_without_a_link_stay()
    {
        DraftNoteView[] notes = [new(DraftNoteKind.AskedBack, null)];

        DraftNotes.Current(notes, []).ShouldBe(notes);
    }

    [Test]
    public void A_read_note_stays_while_the_Auditus_behind_it_holds_and_is_gone_else()
    {
        ReadNoteView[] notes = [new("http://127.0.0.1:5080/notes/x", new AppTarget(ConnectionId, RatioKnownApps.AuditusServerName, Address, "http://127.0.0.1:5080"))];
        var auditus = Connection(RatioKnownApps.AuditusServerName) with { ServerName = RatioKnownApps.AuditusServerName, Key = AuditusConnection.App };

        DraftNotes.Current(notes, [auditus]).ShouldBe(notes);
        DraftNotes.Current(notes, []).ShouldBeEmpty();
        DraftNotes.Current(notes, [auditus with { BaseUrl = "http://127.0.0.1:5081/mcp" }]).ShouldBeEmpty();
        DraftNotes.Current(notes, [Connection()]).ShouldBeEmpty();
    }

    private static McpClientConnectionSummary Connection(string? accepted = RatioKnownApps.DictorServerName) =>
        new(
            ConnectionId, "dictor", "Dictor", Address, "1234", DateTime.UtcNow, true, RatioKnownApps.DictorServerName, "1.0.0", accepted,
            "1.0.0", false, null, null, DateTime.UtcNow, McpClientConnectionStatus.Ok, new McpClientToolCounts(0, 0, 0, 0, 0), false, null)
        {
            MadeBySetup = true,
            Key = DictorConnection.App,
        };
}
