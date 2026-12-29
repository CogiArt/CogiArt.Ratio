// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The background service of the weekly reading. At the start it marks a reading a restart cut off as interrupted. Then, shortly
/// after the start and every hour, it tidies and, for every owner whose switch is on, connects <see cref="LongTurnDue"/> (when)
/// with the runner (what). A try that sent nothing is repeated the next day.
/// </summary>
/// <param name="scopes">Creates the scope of each database step</param>
/// <param name="runner">Reads</param>
/// <param name="clock">The time source</param>
/// <param name="logger">The zone once at the start, and exception types</param>
public sealed class LongTurnReadingWorker(IServiceScopeFactory scopes, LongTurnReadingRunner runner, TimeProvider clock, ILogger<LongTurnReadingWorker> logger)
    : BackgroundService
{
    private readonly Dictionary<int, DateTime> _unsentAt = [];

    /// <summary>Reads for the owner if a reading is due at this time.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="stoppingToken">Cancelled when the app stops</param>
    internal async Task<ReadingAttempt> TryReadAsync(int ownerId, CancellationToken stoppingToken)
    {
        if (await runner.HistoryAsync(ownerId, stoppingToken) is not { } history)
        {
            return ReadingAttempt.SwitchedOff;
        }

        if (_unsentAt.TryGetValue(ownerId, out var unsent))
        {
            history = history with { LastUnsentUtc = unsent };
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (!LongTurnDue.MayStart(now, clock.LocalTimeZone, history))
        {
            return ReadingAttempt.NotDue;
        }

        var attempt = await runner.RunAsync(ownerId, stoppingToken);
        if (attempt is ReadingAttempt.Busy or ReadingAttempt.NoModel or ReadingAttempt.Failed or ReadingAttempt.Cancelled)
        {
            _unsentAt[ownerId] = now;
        }

        return attempt;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Weekly reading: the night window is reckoned in the time zone {TimeZone}", clock.LocalTimeZone.Id);
        await TryAsync(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IReadingStore>().SettleInterruptedAsync(cancellationToken);
        });
        await base.StartAsync(cancellationToken);
    }

    /// <summary>One look at every owner whose switch is on.</summary>
    /// <param name="stoppingToken">Cancelled when the app stops</param>
    internal async Task LookAsync(CancellationToken stoppingToken)
    {
        await TryAsync(() => runner.PurgeAsync(stoppingToken));
        IReadOnlyList<int> owners = [];
        await TryAsync(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            owners = await scope.ServiceProvider.GetRequiredService<IReadingStore>().LongTurnOwnersAsync(stoppingToken);
        });
        foreach (var ownerId in owners)
        {
            await TryAsync(async () =>
            {
                await runner.TidyAsync(ownerId, stoppingToken);
                await TryReadAsync(ownerId, stoppingToken);
            });
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(ReadingLimits.FirstLookMinutes), clock, stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(ReadingLimits.LookIntervalMinutes), clock);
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
            logger.LogWarning("Weekly reading: a step failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
