// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// At the start deletes what expired and brings the stored conversations back, before any request is served; then deletes what
/// expired once a day.
/// </summary>
public sealed class ConversationKeeper(IConversationArchive archive, TimeProvider clock, ILogger<ConversationKeeper> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await TryAsync(async () =>
        {
            await archive.DeleteExpiredAsync(cancellationToken);
            await archive.LoadAsync(cancellationToken);
        });
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await TryAsync(() => archive.DeleteExpiredAsync(stoppingToken));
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
