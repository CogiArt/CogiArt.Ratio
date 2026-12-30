// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>
/// The background service of the reading for habits. Every hour, half an hour after the look of the reading for long turns, it tidies
/// and, for every owner whose switch is on, connects <see cref="LongTurnDue"/> (when) with the runner (what). A try that sent nothing is
/// repeated the next day.
/// </summary>
/// <param name="scopes">Creates the scope of the database step</param>
/// <param name="runner">Reads</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Exception types only</param>
public sealed class HabitWorker(IServiceScopeFactory scopes, HabitRunner runner, TimeProvider clock, ILogger<HabitWorker> logger)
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

        _unsentAt[ownerId] = now;
        return await runner.RunAsync(ownerId, stoppingToken);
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
            owners = await scope.ServiceProvider.GetRequiredService<IHabitStore>().OwnersAsync(stoppingToken);
        });
        foreach (var ownerId in owners)
        {
            await TryAsync(() => TryReadAsync(ownerId, stoppingToken));
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromMinutes(HabitLimits.FirstLookMinutes), clock, stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(HabitLimits.LookIntervalMinutes), clock);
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
            logger.LogWarning("Habits: a step failed ({ExceptionType})", exception.GetType().Name);
        }
    }
}
