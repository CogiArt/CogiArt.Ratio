// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// The one place beside the run loop that calls a tool of another app (<c>ToolCallPathGuardTests</c>). It calls exactly <c>list_drafts</c>,
/// <c>list_notes</c> and <c>get_note</c>, only when the owner set the tool to run without asking and it only reads, through the library's own
/// checks and audit. Everything but a whole Ok answer counts as not read. Each app has a run of its own, so
/// nothing of one app can reach the other. Dictor may pass things on: its run is the only one in Ratio that begins as not foreign, which is
/// true, because it belongs to no conversation and makes one call with fixed arguments. The run of Auditus is foreign from its start, and
/// Auditus is read only over a connection that passes nothing on, because an id from its answer goes back to it. No model is called and nothing is stored here.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner</param>
/// <param name="connections">The library's connection list</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Source names and exception types only</param>
public sealed class OpenItemReader(
    IKcMcpClientService mcp, McpClientConnectionService connections, TimeProvider clock, ILogger<OpenItemReader> logger) : IOpenItemReader
{
    public async Task<IReadOnlyList<SourceRead>> ReadAsync(IReadOnlyList<Guid> notesToAsk, CancellationToken cancellationToken)
    {
        var stored = await connections.ListAsync(cancellationToken);
        var apps = KnownAppConnections.From(stored);
        var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Stored, cancellationToken);
        var dictor = Choose(stored, apps, catalog, RatioKnownApps.Dictor, DictorListProtocol.ListDrafts);
        var auditus = Choose(stored, apps, catalog, RatioKnownApps.Auditus, AuditusNoteProtocol.ListNotes);
        var auditusState = auditus is { State: OpenItemReadState.Read, Connection.ReachesOutside: true } ? OpenItemReadState.NotAllowed : auditus.State;
        if (dictor.State != OpenItemReadState.Read && auditusState != OpenItemReadState.Read)
        {
            return [SourceRead.Without(OpenItemSource.Dictor, dictor.State), SourceRead.Without(OpenItemSource.Auditus, auditusState)];
        }

        return
        [
            dictor.State == OpenItemReadState.Read
                ? await GuardedAsync(OpenItemSource.Dictor, limit => DictorAsync(dictor.Tool!, apps, limit), cancellationToken)
                : SourceRead.Without(OpenItemSource.Dictor, dictor.State),
            auditusState == OpenItemReadState.Read
                ? await GuardedAsync(
                    OpenItemSource.Auditus,
                    limit => AuditusAsync(auditus.Tool!, Tool(catalog, auditus.Connection!.Id, AuditusNoteProtocol.GetNote), apps, notesToAsk, limit),
                    cancellationToken)
                : SourceRead.Without(OpenItemSource.Auditus, auditusState),
        ];
    }

    private static (OpenItemReadState State, McpClientConnectionSummary? Connection, McpClientToolDescriptor? Tool) Choose(
        IReadOnlyList<McpClientConnectionSummary> stored, KnownAppConnections apps, McpClientCatalog catalog, string app, string toolName)
    {
        var connection = stored.Where(candidate => candidate.Enabled && apps.AppOf(candidate.Id) == app)
            .OrderByDescending(candidate => apps.MadeOwn(candidate.Id))
            .FirstOrDefault();
        if (connection is null)
        {
            return (OpenItemReadState.NotConnected, null, null);
        }

        return Tool(catalog, connection.Id, toolName) is { } tool
            ? (OpenItemReadState.Read, connection, tool)
            : (OpenItemReadState.NotAllowed, connection, null);
    }

    private static McpClientToolDescriptor? Tool(McpClientCatalog catalog, Guid connectionId, string toolName) =>
        catalog.Tools.FirstOrDefault(tool => tool.ConnectionId == connectionId
            && string.Equals(tool.ToolName, toolName, StringComparison.Ordinal)
            && tool.Policy == McpClientToolPolicy.Allowed
            && tool.ReadOnlyHint);

    private async Task<SourceRead> GuardedAsync(
        OpenItemSource source, Func<CancellationToken, Task<SourceRead?>> read, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(OpenItemLimits.ReadTimeoutSeconds));
        try
        {
            return await read(limit.Token) ?? SourceRead.Without(source, OpenItemReadState.NotReached);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Still open: {Source} could not be read ({ExceptionType})", source, exception.GetType().Name);
            return SourceRead.Without(source, OpenItemReadState.NotReached);
        }
    }

    private async Task<SourceRead?> DictorAsync(McpClientToolDescriptor list, KnownAppConnections apps, CancellationToken cancellationToken)
    {
        var arguments = new JsonObject
        {
            [DictorOrderStates.StateKey] = DictorOrderStates.AllValue,
            [DictorOrderStates.LimitArgument] = OpenItemLimits.DictorOrders,
        };
        var result = await mcp.BeginRun(foreignContent: false).CallToolAsync(list.ToolKey, arguments, cancellationToken);
        return DictorOrders.Read(result, apps.DictorTargetOf(list.ConnectionId)?.WebBase) is { } entries
            ? new SourceRead(OpenItemSource.Dictor, OpenItemReadState.Read, Now(), entries, entries.Count >= OpenItemLimits.DictorOrders, ConnectionId: list.ConnectionId)
            : null;
    }

    private async Task<SourceRead?> AuditusAsync(
        McpClientToolDescriptor list, McpClientToolDescriptor? single, KnownAppConnections apps, IReadOnlyList<Guid> notesToAsk,
        CancellationToken cancellationToken)
    {
        var run = mcp.BeginRun(foreignContent: true);
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        var named = false;
        var entries = new Dictionary<Guid, SourceEntry>();
        var hasMore = false;
        foreach (var arguments in Lists(DateOnly.FromDateTime(Now())))
        {
            (IReadOnlyList<SourceEntry> Entries, bool HasMore)? read = null;
            foreach (var take in OpenItemLimits.NotesPerList)
            {
                arguments[AuditusNoteProtocol.TakeArgument] = take;
                var result = await run.CallToolAsync(list.ToolKey, arguments, cancellationToken);
                if (UntrustedAnswer.WasCut(result))
                {
                    // There are notes, only too long for one answer; when even one is, the page says that Ratio read only a part.
                    read = ([], true);
                    continue;
                }

                read = AuditusNotes.ReadList(result, take);
                TakeNames(result, read?.Entries ?? []);
                break;
            }

            if (read is not { } page)
            {
                return null;
            }

            hasMore |= page.HasMore;
            foreach (var entry in page.Entries)
            {
                entries[entry.ExternalId] = entry;
            }
        }

        if (single is not null)
        {
            foreach (var id in notesToAsk.Where(id => !entries.ContainsKey(id)).Take(OpenItemLimits.NotesReadSingly).ToList())
            {
                McpClientCallResult result;
                try
                {
                    result = await run.CallToolAsync(
                        single.ToolKey, new JsonObject { [AuditusNoteProtocol.IdArgument] = id.ToString() }, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // The time is up; the lists already read still count.
                    break;
                }

                if (AuditusNotes.ReadOne(result, id) is { } entry)
                {
                    TakeNames(result, [entry]);
                    entries[id] = entry;
                }
            }
        }

        var web = apps.AuditusTargetOf(list.ConnectionId)?.WebBase;
        return new SourceRead(
            OpenItemSource.Auditus, OpenItemReadState.Read, Now(), [.. entries.Values.Select(entry => entry with
            {
                Link = web is null ? null : web + AuditusWeb.NotePath + entry.ExternalId.ToString(AuditusWeb.NoteIdFormat),
            })], hasMore, named ? ReadableNames.ForOwner(names) : null,
            list.ConnectionId);

        // A placeholder an answer uses without naming it may stand for someone else than in another answer, so it becomes unknown.
        void TakeNames(McpClientCallResult result, IReadOnlyList<SourceEntry> used)
        {
            if (!apps.GivesNames(list.ConnectionId))
            {
                return;
            }

            var given = result.ReadableNames is { } answer ? ReadableNames.Clean(answer.Values) : new Dictionary<string, string?>();
            named |= result.ReadableNames is not null;
            ReadableNames.Add(names, given);
            ReadableNames.Add(names, used.SelectMany(entry => ReadableNames.In(entry.Title).Concat(ReadableNames.In(entry.Detail)))
                .Where(placeholder => !given.ContainsKey(placeholder))
                .Select(placeholder => KeyValuePair.Create(placeholder, (string?)null)));
        }
    }

    private static IEnumerable<JsonObject> Lists(DateOnly today)
    {
        var since = AuditusNotes.Day(today.AddDays(-OpenItemLimits.NotesReceivedWithinDays));
        yield return Open(since, AuditusNoteProtocol.HasDeadlineArgument, true);
        var requests = Open(since, AuditusNoteProtocol.KindArgument, AuditusNoteProtocol.RequestValue);
        requests[AuditusNoteProtocol.MinImportanceArgument] = OpenItemLimits.RequestMinImportance;
        yield return requests;
    }

    private static JsonObject Open(string since, string filter, JsonNode value) => new()
    {
        [AuditusNoteProtocol.StateArgument] = AuditusNoteProtocol.OpenValue,
        [filter] = value,
        [AuditusNoteProtocol.ReceivedSinceArgument] = since,
    };

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
