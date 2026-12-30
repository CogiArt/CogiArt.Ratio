// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Promises;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// At the start deletes what expired, brings the stored conversations back and settles the rows of the record of actions that a restart
/// interrupted, before any request is served; then once a day deletes what expired (conversations, and the record's rows after their
/// own period), stores what changed in the record without a run's work and tidies the promises. While
/// how long conversations live is not known, their deletion is tried again after <see cref="UnknownRetentionRetry"/>.
/// </summary>
public sealed class ConversationKeeper(
    IConversationArchive archive, IActionRecordArchive record, PromiseTidy promises, TimeProvider clock,
    ILogger<ConversationKeeper> logger) : BackgroundService
{
    public static readonly TimeSpan UnknownRetentionRetry = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private bool _postponed;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TryAsync(() => DeleteConversationsAsync(cancellationToken));
        await TryAsync(() => archive.LoadAsync(cancellationToken));
        await TryRecordAsync(async () =>
        {
            await record.SettleInterruptedAsync(cancellationToken);
            await record.DeleteExpiredAsync(cancellationToken);
        });
        await TryAsync(() => promises.TidyAsync(cancellationToken));
        await base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(KeepConversationsAsync(stoppingToken), KeepRecordAsync(stoppingToken));

    private async Task KeepConversationsAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(NextDeletion(), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await TryAsync(() => DeleteConversationsAsync(stoppingToken));
            timer.Period = NextDeletion();
        }
    }

    private async Task KeepRecordAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await TryRecordAsync(async () =>
            {
                await record.SaveChangedAsync();
                await record.DeleteExpiredAsync(stoppingToken);
            });
            await TryAsync(() => promises.TidyAsync(stoppingToken));
        }
    }

    private async Task DeleteConversationsAsync(CancellationToken cancellationToken) =>
        _postponed = !await archive.DeleteExpiredAsync(cancellationToken);

    private TimeSpan NextDeletion() => _postponed ? UnknownRetentionRetry : Interval;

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
