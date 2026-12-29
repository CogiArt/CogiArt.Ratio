// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// At the start deletes what expired, brings the stored conversations back and settles the rows of the record of actions that a restart
/// interrupted, before any request is served; then once a day deletes what expired (conversations, and the record's rows after their
/// own period) and stores what changed in the record without a run's work.
/// </summary>
public sealed class ConversationKeeper(
    IConversationArchive archive, IActionRecordArchive record, TimeProvider clock, ILogger<ConversationKeeper> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TryAsync(async () =>
        {
            await archive.DeleteExpiredAsync(cancellationToken);
            await archive.LoadAsync(cancellationToken);
        });
        await TryRecordAsync(async () =>
        {
            await record.SettleInterruptedAsync(cancellationToken);
            await record.DeleteExpiredAsync(cancellationToken);
        });
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await TryAsync(() => archive.DeleteExpiredAsync(stoppingToken));
            await TryRecordAsync(async () =>
            {
                await record.SaveChangedAsync();
                await record.DeleteExpiredAsync(stoppingToken);
            });
        }
    }

    private async Task TryRecordAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("The record of actions could not be kept up to date ({ExceptionType}).", exception.GetType().Name);
        }
    }

    private async Task TryAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("The stored conversations could not be kept up to date ({ExceptionType}).", exception.GetType().Name);
        }
    }
}
