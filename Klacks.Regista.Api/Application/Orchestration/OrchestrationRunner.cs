// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Works runs in the background (singleton, also the hosted service that ends them): each piece of work gets its own service scope (its
/// own database context and library run handle, never the request's), the run's cancellation, and the owner's work gate, which it
/// releases when it ends. A failure that escapes the work stops the run, so a run is never left working. On shutdown every run is
/// cancelled and awaited before the services go away.
/// </summary>
/// <param name="scopes">Creates the scope of each piece of work</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class OrchestrationRunner(IServiceScopeFactory scopes, ILogger<OrchestrationRunner> logger) : IHostedService
{
    private readonly ConcurrentDictionary<Guid, (OrchestrationRunState State, Task Work)> _working = new();

    /// <summary>Starts the work; the lease passes to it and is released when it ends.</summary>
    /// <param name="state">The run</param>
    /// <param name="lease">The owner's work gate, already entered</param>
    /// <param name="work">The work in the new scope, with the run's cancellation</param>
    public void Launch(OrchestrationRunState state, OwnerWorkLease lease, Func<OrchestrationService, CancellationToken, Task> work)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Task.Run(async () =>
        {
            await started.Task;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await work(scope.ServiceProvider.GetRequiredService<OrchestrationService>(), state.Cancellation);
            }
            catch (Exception exception)
            {
                logger.LogWarning("Orchestration run {RunId} work failed with {ExceptionType}", state.Id, exception.GetType().Name);
                state.Stop(exception is OperationCanceledException ? OrchestrationStopReason.Cancelled : OrchestrationStopReason.ModelFailed);
            }
            finally
            {
                _working.TryRemove(state.Id, out _);
                lease.Dispose();
            }
        });
        _working[state.Id] = (state, task);
        started.SetResult();
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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
