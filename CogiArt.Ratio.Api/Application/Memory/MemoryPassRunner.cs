// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Runs the memory pass of an answered run in the background (singleton, also the hosted service that ends the passes): only for a run
/// whose memory part is Pending, after the run's work released the owner's work gate, in its own service scope, with its own caps
/// (<see cref="MemoryPass"/>), never with the run's cancellation or budget. A pass that fails or is launched while the app stops notes
/// nothing, and the run says that it could not check. On shutdown every pass is cancelled and awaited.
/// </summary>
/// <param name="scopes">Creates the scope of each pass</param>
/// <param name="runs">The runs in memory (the owner's messages of the conversation)</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class MemoryPassRunner(IServiceScopeFactory scopes, OrchestrationRunStore runs, ILogger<MemoryPassRunner> logger) : IHostedService
{
    private readonly ConcurrentDictionary<Guid, Task> _working = new();
    private readonly CancellationTokenSource _stopping = new();

    /// <param name="state">The run whose work just ended</param>
    public void Launch(OrchestrationRunState state)
    {
        if (state.MemoryState != RunMemoryState.Pending)
        {
            return;
        }

        if (_stopping.IsCancellationRequested)
        {
            state.MemoryNotNoted(checkFailed: true);
            return;
        }

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Task.Run(async () =>
        {
            await started.Task;
            MemoryPassResult? result = null;
            try
            {
                var request = new MemoryPassRequest(state.OwnerId, state.ConversationId, runs.ConversationOwnerMessages(state),
                    GettingToKnow.AnsweredFields(ConversationWords.Messages(runs.ConversationThrough(state).OrderBy(run => run.Sequence).ToList())));
                await using var scope = scopes.CreateAsyncScope();
                result = await scope.ServiceProvider.GetRequiredService<MemoryPass>().RunAsync(request, _stopping.Token);
                state.FinishMemory(result, await scope.ServiceProvider.GetRequiredService<CorrectionAsker>().AskAsync(state, result, _stopping.Token));
            }
            catch (Exception exception)
            {
                logger.LogWarning("Memory pass of run {RunId} failed with {ExceptionType}", state.Id, exception.GetType().Name);
                state.MemoryNotNoted(checkFailed: result is null);
            }
            finally
            {
                _working.TryRemove(state.Id, out _);
            }
        });
        _working[state.Id] = task;
        started.SetResult();
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _stopping.CancelAsync();
        await Task.WhenAll(_working.Values.ToList()).WaitAsync(cancellationToken);
    }
}
