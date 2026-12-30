// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>
/// Stores the steps a run took on Dictor's drafts, once the run itself is stored, and that a question made a rule (singleton, a
/// scope of its own). A failure is logged and never thrown: neither the run nor a kept rule depends on it.
/// </summary>
/// <param name="scopes">Creates the scope of each save</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class DraftStepRecorder(IServiceScopeFactory scopes, ILogger<DraftStepRecorder> logger)
{
    /// <param name="state">The run whose work just ended</param>
    public async Task SaveAsync(OrchestrationRunState state)
    {
        var seen = state.DraftSteps();
        if (seen.Count > 0)
        {
            await WriteAsync(state, steps => steps.SaveAsync(state.OwnerId, state.ConversationId, state.Id, seen, CancellationToken.None));
        }
    }

    /// <param name="state">The run whose question made or changed a rule</param>
    public Task MadeRuleAsync(OrchestrationRunState state) =>
        WriteAsync(state, steps => steps.MadeRuleAsync(state.OwnerId, state.Id, CancellationToken.None));

    private async Task WriteAsync(OrchestrationRunState state, Func<IDraftStepStore, Task> write)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await write(scope.ServiceProvider.GetRequiredService<IDraftStepStore>());
        }
        catch (Exception exception)
        {
            logger.LogWarning("Run {RunId}: the steps on its drafts could not be stored ({ExceptionType})", state.Id, exception.GetType().Name);
        }
    }
}
