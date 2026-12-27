// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The background job that fills missing vectors. It ends at once without the vector tables or without a model, and when the model
/// becomes unavailable (a failed load, for the rest of the process). After a failure, of one item or of the whole run, it waits and repeats.
/// </summary>
/// <param name="scopes">Creates the scope of each run</param>
/// <param name="status">The result of the start check</param>
/// <param name="model">The embedding model</param>
/// <param name="clock">The time source of the pauses</param>
/// <param name="logger">Exception types only</param>
public sealed class MemoryEmbeddingWorker(
    IServiceScopeFactory scopes, MemoryVectorStatus status, IEmbeddingModel model, TimeProvider clock,
    ILogger<MemoryEmbeddingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (status.State != MemoryVectorState.Ready || !model.IsAvailable)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested && model.IsAvailable)
        {
            var delay = await RunOnceAsync(stoppingToken);
            await Task.Delay(delay, clock, stoppingToken);
        }
    }

    private async Task<TimeSpan> RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<MemoryEmbeddingPass>().RunAsync(stoppingToken);
            return result.Failed > 0 ? MemoryEmbeddingLimits.RetryDelay : result.More ? TimeSpan.Zero : MemoryEmbeddingLimits.IdleDelay;
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Computing memory vectors failed with {ExceptionType}", exception.GetType().Name);
            return MemoryEmbeddingLimits.RetryDelay;
        }
    }
}
