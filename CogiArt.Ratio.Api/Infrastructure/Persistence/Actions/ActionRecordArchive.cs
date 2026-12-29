// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;

/// <summary>
/// The stored record of actions (singleton, a database scope of its own for every call, one writer at a time). Its writes are apart
/// from those of the conversations, so a failing one changes nothing else. A row still to be inserted is removed first, so a write
/// that was stored although it reported a failure (a timeout at the commit) does not stop the later ones.
/// </summary>
/// <param name="scopes">Creates the scope of each call</param>
/// <param name="runs">The runs in memory</param>
/// <param name="builder">Builds the run's row</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Run ids, counts and exception types only</param>
public sealed class ActionRecordArchive(
    IServiceScopeFactory scopes, OrchestrationRunStore runs, IActionCallBuilder builder, TimeProvider clock,
    ILogger<ActionRecordArchive> logger) : IActionRecordArchive
{
    private readonly SemaphoreSlim _writer = new(1, 1);

    public async Task SaveAsync(OrchestrationRunState state)
    {
        using var limit = new CancellationTokenSource(ActionRecordLimits.StoreTimeoutMilliseconds);
        await SaveAsync(state, limit.Token);
    }

    private async Task SaveAsync(OrchestrationRunState state, CancellationToken limit)
    {
        try
        {
            if (state.Actions.Unsaved(state.Status, state.StopReason) is null)
            {
                return;
            }

            await _writer.WaitAsync(limit);
            try
            {
                if (runs.Holds(state) && state.Actions.Unsaved(state.Status, state.StopReason) is { } snapshot)
                {
                    await WriteAsync(state, snapshot, limit);
                    state.Actions.Saved(snapshot);
                }
            }
            finally
            {
                _writer.Release();
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId}: its record could not be stored ({ExceptionType})", state.Id, exception.GetType().Name);
        }
    }

    public async Task SaveChangedAsync()
    {
        using var limit = new CancellationTokenSource(ActionRecordLimits.StoreTimeoutMilliseconds);
        foreach (var state in runs.Held())
        {
            if (limit.IsCancellationRequested)
            {
                return;
            }

            await SaveAsync(state, limit.Token);
        }
    }

    /// <summary>Deletes a conversation's rows in one transaction with the owner's other deletion of it.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="conversationId">The conversation</param>
    /// <param name="alsoDelete">Deletes the rest of the conversation in the same transaction</param>
    /// <param name="deleted">Runs after the commit, while nothing of the record is written</param>
    public async Task DeleteConversationAsync(int ownerId, Guid conversationId, Func<RatioDbContext, Task> alsoDelete, Action deleted)
    {
        await _writer.WaitAsync();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
            await using var transaction = await context.Database.BeginTransactionAsync();
            await alsoDelete(context);
            await context.Set<ActionRun>()
                .Where(row => row.OwnerId == ownerId && row.ConversationId == conversationId)
                .ExecuteDeleteAsync();
            await transaction.CommitAsync();
            deleted();
        }
        finally
        {
            _writer.Release();
        }
    }

    public async Task DeleteAllAsync(int ownerId)
    {
        await _writer.WaitAsync();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<RatioDbContext>().Set<ActionRun>()
                .Where(row => row.OwnerId == ownerId)
                .ExecuteDeleteAsync();
            foreach (var state in runs.Held().Where(state => state.OwnerId == ownerId))
            {
                state.Actions.Forget();
            }
        }
        finally
        {
            _writer.Release();
        }
    }

    public async Task<int> CountAsync(int ownerId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RatioDbContext>().Set<ActionCall>()
            .CountAsync(row => row.OwnerId == ownerId, cancellationToken);
    }

    public async Task SettleInterruptedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        await context.Set<ActionCall>()
            .Where(row => row.Outcome == ActionCallOutcome.Waiting)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Outcome, ActionCallOutcome.NotRun), cancellationToken);
        await context.Set<ActionRun>()
            .Where(row => row.Status == OrchestrationRunStatus.Working || row.Status == OrchestrationRunStatus.AwaitingConfirmation)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, OrchestrationRunStatus.Stopped)
                    .SetProperty(row => row.StopReason, OrchestrationStopReason.Interrupted),
                cancellationToken);
    }

    public async Task DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        await _writer.WaitAsync(cancellationToken);
        try
        {
            var cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-ActionRecordLimits.RetentionDays);
            await using var scope = scopes.CreateAsyncScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<RatioDbContext>().Set<ActionRun>()
                .Where(row => row.StartedUtc <= cutoff)
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted > 0)
            {
                logger.LogInformation("Deleted the record of {Count} expired runs", deleted);
            }
        }
        finally
        {
            _writer.Release();
        }
    }

    private async Task WriteAsync(OrchestrationRunState state, ActionSnapshot snapshot, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<RatioDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var known = await context.Set<ActionRun>()
            .Where(row => row.RunId == state.Id)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, snapshot.Status).SetProperty(row => row.StopReason, snapshot.StopReason),
                cancellationToken);
        if (known == 0 && snapshot.Writes.Any(write => write.Insert))
        {
            var run = builder.BuildRun(state.Id, state.OwnerId, state.ConversationId, state.StartedUtc);
            run.Status = snapshot.Status;
            run.StopReason = snapshot.StopReason;
            context.Add(run);
        }

        var inserted = snapshot.Writes.Where(write => write.Insert).ToList().ConvertAll(write => write.Call.Id);
        if (inserted.Count > 0)
        {
            await context.Set<ActionCall>().Where(row => inserted.Contains(row.Id)).ExecuteDeleteAsync(cancellationToken);
        }

        foreach (var write in snapshot.Writes)
        {
            if (write.Insert)
            {
                context.Add(write.Call);
                context.AddRange(write.Entry.Arguments);
            }
            else
            {
                await UpdateAsync(context, write.Call, cancellationToken);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task<int> UpdateAsync(RatioDbContext context, ActionCall call, CancellationToken cancellationToken) =>
        context.Set<ActionCall>()
            .Where(row => row.Id == call.Id)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Outcome, call.Outcome)
                    .SetProperty(row => row.NotRunReason, call.NotRunReason)
                    .SetProperty(row => row.LibraryOutcome, call.LibraryOutcome)
                    .SetProperty(row => row.Withheld, call.Withheld)
                    .SetProperty(row => row.OwnerAct, call.OwnerAct)
                    .SetProperty(row => row.ConfirmReason, call.ConfirmReason)
                    .SetProperty(row => row.BroughtContent, call.BroughtContent),
                cancellationToken);
}
