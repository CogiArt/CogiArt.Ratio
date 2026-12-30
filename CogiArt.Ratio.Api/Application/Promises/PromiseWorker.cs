// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// The background service of the promises: shortly after the start and every hour it asks the runner for every owner whose switch is
/// on. The runner decides whether a round is due.
/// </summary>
/// <param name="scopes">Creates the scope of the database step</param>
/// <param name="runner">Runs a round</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Exception types only</param>
public sealed class PromiseWorker(IServiceScopeFactory scopes, PromiseRunner runner, TimeProvider clock, ILogger<PromiseWorker> logger)
    : BackgroundService
{
    /// <summary>One look at every owner whose switch is on.</summary>
    /// <param name="stoppingToken">Cancelled when the app stops</param>
    internal async Task LookAsync(CancellationToken stoppingToken)
    {
        IReadOnlyList<int> owners = [];
        await TryAsync(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            owners = await scope.ServiceProvider.GetRequiredService<IPromiseStore>().OwnersAsync(stoppingToken);
        });
        foreach (var ownerId in owners)
        {
            await TryAsync(() => runner.RunAsync(ownerId, stoppingToken));
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(PromiseLimits.FirstLookMinutes), clock, stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(PromiseLimits.LookIntervalMinutes), clock);
        do
        {
            await LookAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task TryAsync(Func<Task> work)
    {
        try
        {
            await work();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Promises: a step failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
