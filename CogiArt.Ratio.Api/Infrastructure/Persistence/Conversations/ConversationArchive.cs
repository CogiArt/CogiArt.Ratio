// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;

/// <summary>
/// The stored conversations (singleton, a database scope of its own for every call, one writer at a time). A row that cannot be read
/// is not loaded, and every other run of its conversation is then taken as holding foreign content. Nothing of a conversation is
/// logged. After a run was stored its record of actions is stored too, in a transaction of its own
/// (<see cref="ActionRecordArchive"/>); a deletion by the owner takes the record's rows along, an expiry does not. The expiry asks how
/// long conversations live before it takes the writer, so no save waits for the house (an older cutoff only keeps more).
/// </summary>
public sealed class ConversationArchive(
    IServiceScopeFactory scopes, OrchestrationRunStore store, ActionRecordArchive record, TimeProvider clock,
    IConversationRetention retention, ILogger<ConversationArchive> logger) : IConversationArchive
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly SemaphoreSlim _writer = new(1, 1);

    public async Task SaveAsync(OrchestrationRunState state)
    {
        await _writer.WaitAsync();
        try
        {
            if (!store.Holds(state))
            {
                return;
            }

            var record = state.Record(Now());
            await using var scope = scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
            var rows = context.Set<ConversationRunRow>();
            var row = await rows.FindAsync(state.Id);
            if (row is null)
            {
                row = new ConversationRunRow { Id = state.Id, OwnerId = state.OwnerId, ConversationId = state.ConversationId };
                rows.Add(row);
            }

            row.Sequence = state.Sequence;
            row.LastMessageUtc = state.LastMessageUtc;
            row.Closed = state.Dismissed;
            row.Data = JsonSerializer.Serialize(record, Json);
            await context.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId}: it could not be stored ({ExceptionType})", state.Id, exception.GetType().Name);
        }
        finally
        {
            _writer.Release();
        }

        await record.SaveAsync(state);
    }

    public async Task DeleteAsync(int ownerId, Guid conversationId)
    {
        await _writer.WaitAsync();
        try
        {
            await record.DeleteConversationAsync(
                ownerId, conversationId,
                context => context.Set<ConversationRunRow>()
                    .Where(row => row.OwnerId == ownerId && row.ConversationId == conversationId)
                    .ExecuteDeleteAsync(),
                () => store.Remove(ownerId, conversationId));
        }
        finally
        {
            _writer.Release();
        }
    }

    public async Task<bool> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        if (await retention.ExpiredAtOrBeforeFreshAsync(Now(), cancellationToken) is not { } cutoff)
        {
            return false;
        }

        await _writer.WaitAsync(cancellationToken);
        try
        {
            // Asked while nothing is stored: a conversation that got a message meanwhile, or works, or waits, is not touched.
            var held = store.LiveConversationIds(cutoff);
            await using var scope = scopes.CreateAsyncScope();
            var rows = scope.ServiceProvider.GetRequiredService<RatioDbContext>().Set<ConversationRunRow>();
            var deleted = await rows
                .Where(row => !held.Contains(row.ConversationId)
                    && !rows.Any(newer => newer.ConversationId == row.ConversationId && newer.LastMessageUtc > cutoff))
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted > 0)
            {
                logger.LogInformation("Deleted {Count} expired runs of stored conversations", deleted);
            }

            store.RemoveExpired(cutoff);
            return true;
        }
        finally
        {
            _writer.Release();
        }
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<RatioDbContext>().Set<ConversationRunRow>()
            .AsNoTracking()
            .OrderBy(row => row.Sequence)
            .ToListAsync(cancellationToken);
        foreach (var conversation in rows.GroupBy(row => row.ConversationId))
        {
            var read = conversation.Select(row => (Row: row, Record: Read(row))).ToList();
            var damaged = read.Any(entry => entry.Record is null);
            var history = new List<RunHistoryEntry>();
            var cut = false;
            foreach (var (row, record) in read)
            {
                if (record is not null)
                {
                    var state = OrchestrationRunState.Restore(row.Id, row.OwnerId, row.ConversationId, row.Sequence, row.LastMessageUtc, row.Closed,
                        damaged ? record with { ForeignContent = true } : record, history, cut);
                    cut = state.HistoryCut;
                    store.Restore(state);
                }
            }
        }
    }

    private RunRecord? Read(ConversationRunRow row)
    {
        try
        {
            var record = JsonSerializer.Deserialize<RunRecord>(row.Data, Json);
            return record is { Messages: not null, OwnerSegments: not null, CallNotices: not null, Calls: not null, Drafts: not null } ? record : null;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            logger.LogWarning("Orchestration run {RunId}: its stored form cannot be read ({ExceptionType})", row.Id, exception.GetType().Name);
            return null;
        }
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
