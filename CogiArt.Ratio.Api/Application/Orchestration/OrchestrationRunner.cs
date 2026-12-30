// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Works runs in the background (singleton, also the hosted service that ends them): each piece of work gets its own service scope (its
/// own database context and library run handle, never the request's) with an <see cref="OrchestrationRunLoop"/>, the run's
/// cancellation, and the owner's work gate, which it releases as soon as the work ended (before the scope is disposed, so a client that
/// saw the run's status finds the gate free). A failure that escapes the work stops a run still working, so a run is never left working. On shutdown every run is
/// cancelled and awaited before the services go away. When the work ended and the gate is free, an answered run's memory pass starts
/// (outside the gate and the run's caps).
/// </summary>
/// <param name="scopes">Creates the scope of each piece of work</param>
/// <param name="memory">Starts the memory pass of an answered run once the work released the gate</param>
/// <param name="archive">Stores the run once its work ended</param>
/// <param name="drafts">Stores the steps on Dictor's drafts after the run they belong to</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class OrchestrationRunner(
    IServiceScopeFactory scopes, MemoryPassRunner memory, IConversationArchive archive, DraftStepRecorder drafts, ILogger<OrchestrationRunner> logger) : IHostedService
{
    private readonly ConcurrentDictionary<Guid, (OrchestrationRunState State, Task Work)> _working = new();

    /// <summary>Starts the work; the lease passes to it and is released when it ends.</summary>
    /// <param name="state">The run</param>
    /// <param name="lease">The owner's work gate, already entered</param>
    /// <param name="work">The work in the new scope, with the run's cancellation</param>
    public void Launch(OrchestrationRunState state, OwnerWorkLease lease, Func<OrchestrationRunLoop, CancellationToken, Task> work)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Task.Run(async () =>
        {
            await started.Task;
            var scope = scopes.CreateAsyncScope();
            try
            {
                await work(scope.ServiceProvider.GetRequiredService<OrchestrationRunLoop>(), state.Cancellation);
            }
            catch (Exception exception)
            {
                logger.LogWarning("Orchestration run {RunId} work failed with {ExceptionType}", state.Id, exception.GetType().Name);
                if (state.Status == OrchestrationRunStatus.Working)
                {
                    state.Stop(state.Cancellation.IsCancellationRequested ? OrchestrationStopReason.Cancelled : OrchestrationStopReason.ModelFailed);
                }
            }
            finally
            {
                await archive.SaveAsync(state);
                await drafts.SaveAsync(state);
                _working.TryRemove(state.Id, out _);
                lease.Dispose();
                memory.Launch(state);
                await DisposeQuietlyAsync(scope, state.Id);
            }
        });
        _working[state.Id] = (state, task);
        started.SetResult();
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task DisposeQuietlyAsync(AsyncServiceScope scope, Guid runId)
    {
        try
        {
            await scope.DisposeAsync();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId} scope disposal failed with {ExceptionType}", runId, exception.GetType().Name);
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var running = _working.Values.ToList();
        foreach (var (state, _) in running)
        {
            state.Cancel();
        }

        await Task.WhenAll(running.Select(entry => entry.Work)).WaitAsync(cancellationToken);
    }
}
