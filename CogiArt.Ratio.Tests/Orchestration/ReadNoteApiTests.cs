// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A run's view names the note a <c>get_note</c> call of the owner's Auditus read: the id from the answer, the address from the stored
/// connection, nothing else of the note. Fake app and scripted model only.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ReadNoteApiTests
{
    private const string NoteId = "6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b";
    private const string SecretSubject = "Sentinelsubject";
    private const string NoteTool = "get_note";
    private const string ListTool = "list_notes";
    private const string ReadNotes = "readNotes";

    private static readonly string NoteKey = AuditusConnection.App + "__" + NoteTool;

    [Test]
    public async Task A_read_note_is_named_with_the_address_of_the_stored_connection_and_nothing_of_its_text()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));

        var run = await ReadAsync(bed, NoteId);

        var note = run.GetProperty(ReadNotes).EnumerateArray().Single();
        note.GetProperty("url").GetString().ShouldBe(Origin(auditus) + "/notes/" + NoteId);
        note.EnumerateObject().Select(property => property.Name).ShouldBe(["url"]);
        run.GetProperty("drafts").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_note_read_after_the_owners_click_is_named_too()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<McpClientTool>().Where(tool => tool.Name == NoteTool)
                .ExecuteUpdateAsync(set => set.SetProperty(tool => tool.Policy, McpClientToolPolicy.Confirm));
        }

        var waiting = await ReadAsync(bed, NoteId);
        waiting.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Approve");

        run.GetProperty(ReadNotes).EnumerateArray().Single().GetProperty("url").GetString()!.ShouldEndWith("/notes/" + NoteId);
    }

    [TestCase("6F1C2A8E-3B4D-4E5F-9A0B-1C2D3E4F5A6B")]
    [TestCase("{6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b}")]
    [TestCase("6f1c2a8e3b4d4e5f9a0b1c2d3e4f5a6b")]
    [TestCase("6f1c2a8e-3b4d-4e5f-9a0b-1c2d3e4f5a6b/../x")]
    public async Task An_id_of_another_form_gives_no_note(string id)
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(id));

        var run = await ReadAsync(bed, NoteId);

        run.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_note_that_is_not_there_gives_no_note()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => new CallToolResult
        {
            IsError = true, Content = [new TextContentBlock { Text = "{\"code\":\"not_found\"}" }],
        });

        var run = await ReadAsync(bed, NoteId);

        run.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_declined_read_gives_no_note()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Set<McpClientTool>().Where(tool => tool.Name == NoteTool)
                .ExecuteUpdateAsync(set => set.SetProperty(tool => tool.Policy, McpClientToolPolicy.Confirm));
        }

        var waiting = await ReadAsync(bed, NoteId);
        var run = await bed.DecideAndSettleAsync(
            waiting.GetProperty("id").GetGuid(), waiting.GetProperty("pending")[0].GetProperty("id").GetGuid(), "Decline");

        run.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_list_of_notes_gives_no_note()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(AuditusConnection.App + "__" + ListTool));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Here."));

        var run = await bed.RunAsync("What came in?");

        run.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task A_connection_typed_in_by_hand_gives_no_note_however_it_names_itself()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(peerServerName: RatioKnownApps.AuditusServerName, setupMade: false);
        bed.Peer!.OnCall = _ => Note(NoteId);
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(OrchestrationTestBed.Key(FakeAppPeer.ListTool)));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Here."));

        var run = await bed.RunAsync("Read it.");

        run.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Several_notes_are_each_named_once_and_at_most_three()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        var ids = Enumerable.Range(1, 4).Select(number => $"11111111-2222-4333-8444-55555555555{number}").ToArray();
        await using var auditus = await PairedAuditus.PairAsync(bed, request => Note(request.Arguments!["id"].GetString()!));
        foreach (var id in ids.Prepend(ids[0]))
        {
            bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(NoteKey, new { id }));
        }

        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Read."));

        var run = await bed.RunAsync("Read them.");

        run.GetProperty(ReadNotes).EnumerateArray().Select(note => note.GetProperty("url").GetString()!.Split('/')[^1])
            .ShouldBe(ids.Take(3));
    }

    [Test]
    public async Task A_stored_conversation_keeps_the_note_beside_the_drafts_and_an_older_form_still_loads()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));
        var run = await ReadAsync(bed, NoteId);
        var runId = run.GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(runId);
        var stored = await StoredAsync();
        stored.ShouldContain("\"readNotes\"");
        stored.ShouldContain("\"drafts\": []");

        await bed.RestartAsync();
        (await bed.ReadAsync(runId)).GetProperty(ReadNotes).GetArrayLength().ShouldBe(1);

        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE conversation_runs SET data = data - 'readNotes'");
        }

        await bed.RestartAsync();
        var older = await bed.ReadAsync(runId);
        older.GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
        older.GetProperty("messages").GetArrayLength().ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task The_note_goes_when_the_connection_is_removed()
    {
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false);
        await using var auditus = await PairedAuditus.PairAsync(bed, _ => Note(NoteId));
        var runId = (await ReadAsync(bed, NoteId)).GetProperty("id").GetGuid();
        var connections = JsonDocument.Parse(await bed.Client.GetStringAsync("/api/mcp-client/connections")).RootElement;

        (await bed.Client.DeleteAsync($"/api/mcp-client/connections/{connections[0].GetProperty("id").GetGuid()}"))
            .IsSuccessStatusCode.ShouldBeTrue();

        (await bed.ReadAsync(runId)).GetProperty(ReadNotes).GetArrayLength().ShouldBe(0);
    }

    private static Task<JsonElement> ReadAsync(OrchestrationTestBed bed, string id)
    {
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Call(NoteKey, new { id }));
        bed.Llm.Steps.Enqueue(_ => ScriptedLlm.Text("Read."));
        return bed.RunAsync("Read the note.");
    }

    private static string Origin(FakeAppPeer peer) => new Uri(peer.BaseUrl).GetLeftPart(UriPartial.Authority);

    private static CallToolResult Note(string id) => FakeAppPeer.Text(JsonSerializer.Serialize(new
    {
        untrustedExternalContent = true,
        notice = "data",
        data = new { id, state = "Open", subject = SecretSubject, receivedUtc = "2026-12-01T08:00:00Z" },
    }));

    private static async Task<string> StoredAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var rows = await context.Database.SqlQuery<string>($"SELECT data::text AS \"Value\" FROM conversation_runs").ToListAsync();
        return string.Join("\n", rows);
    }
}
