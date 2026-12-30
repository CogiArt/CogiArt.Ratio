// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Drafts;

/// <summary>
/// Decides after the memory pass whether the owner is asked if the change of a draft holds from now on (scoped). Only for the
/// newest run of the conversation the owner is in: under any other the question would not be seen, and yet be used up. Never when the pass
/// found something in the same message or shows a card, so one sentence never brings two questions. Calls no model.
/// </summary>
/// <param name="steps">The steps on the drafts</param>
/// <param name="runs">Tells the newest run</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class CorrectionAsker(IDraftStepStore steps, OrchestrationRunStore runs, ILogger<CorrectionAsker> logger)
{
    /// <param name="state">The answered run</param>
    /// <param name="pass">What the memory pass came to</param>
    /// <param name="cancellationToken">Ends the work on shutdown</param>
    public async Task<CorrectionQuestion?> AskAsync(OrchestrationRunState state, MemoryPassResult pass, CancellationToken cancellationToken)
    {
        var seen = state.DraftSteps();
        if (pass.Found || pass.Offered.Count > 0 || pass.Stored.Count > 0 || pass.Incomplete || !seen.Any(step => step is { Revision: true, Ready: true }))
        {
            return null;
        }

        var words = CorrectionWords.Of(state.OwnerSegments);
        if (words.Length == 0 || runs.CurrentRunIds(state.OwnerId).LastOrDefault() != state.Id)
        {
            return null;
        }

        try
        {
            return await steps.TryAskAsync(state.OwnerId, state.ConversationId, state.Id, cancellationToken) is { } orderId
                ? new CorrectionQuestion(words, seen.First(step => step.OrderId == orderId).Template)
                : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Run {RunId}: whether to ask about a change could not be decided ({ExceptionType})", state.Id, exception.GetType().Name);
            return null;
        }
    }
}
