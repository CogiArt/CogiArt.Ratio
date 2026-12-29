// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// Collects the record of a run while it works (singleton). Nothing here ever throws or changes the run: a failure to build or store
/// is logged by its exception type only. A row is stored at the attempt and again when the call ended.
/// </summary>
/// <param name="builder">Builds the rows</param>
/// <param name="archive">Stores them</param>
/// <param name="runs">The runs in memory (the owner's messages of the conversation, to compare values with)</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Run ids and exception types only</param>
public sealed class ActionRecorder(
    IActionCallBuilder builder, IActionRecordArchive archive, OrchestrationRunStore runs, TimeProvider clock, ILogger<ActionRecorder> logger)
{
    /// <summary>Records an attempt; null when it could not be recorded.</summary>
    /// <param name="state">The run</param>
    /// <param name="call">The model's call</param>
    /// <param name="notRun">Ratio's own refusal, or null when the library is asked now</param>
    public async Task<ActionEntry?> AttemptAsync(OrchestrationRunState state, LLMFunctionCall call, ActionNotRunReason? notRun = null)
    {
        ActionEntry? entry = null;
        Note(state, () =>
        {
            entry = builder.Build(new ActionAttempt(
                state.OwnerId, state.Id, state.Actions.NextOrdinal(), clock.GetUtcNow().UtcDateTime, state.Toolset, call, notRun,
                state.HistoryCut, state.Sources(), () => SearchTexts(state),
                exception => logger.LogWarning(
                    "Orchestration run {RunId}: an argument could not be compared ({ExceptionType})", state.Id, exception.GetType().Name)));
            state.Actions.Add(entry);
        });
        await StoreAsync(state);
        return entry;
    }

    /// <summary>Everything the values of a call are looked up in, as it is now.</summary>
    private ActionSearchTexts SearchTexts(OrchestrationRunState state)
    {
        var segments = runs.ConversationOwnerMessages(state).SelectMany(message => message).ToList();
        return new ActionSearchTexts(
            segments.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => segment.Text).ToList(),
            segments.Where(segment => segment.Kind != MessageSegmentKind.Speech).Select(segment => segment.Text).ToList(),
            EarlierResultTexts.Of(state.HistoryForRequest()),
            state.ActionTexts);
    }

    /// <summary>The library threw: a write it did not send did not run; anything else may have.</summary>
    public void Threw(OrchestrationRunState state, ActionEntry? entry, Exception exception) => Change(state, entry, call =>
        call.Outcome = exception is OperationCanceledException && !call.Reads ? ActionCallOutcome.NotRun : ActionCallOutcome.MayHaveRun);

    /// <summary>
    /// The library answered. When it returns the card an identical call already waits for, there is one card and one execution: the
    /// waiting row stays the first call's, and this one did not run.
    /// </summary>
    /// <param name="state">The run</param>
    /// <param name="entry">The attempt</param>
    /// <param name="functionName">The name the model called</param>
    /// <param name="result">The library's result; nothing of its content is kept</param>
    public Task ReturnedAsync(OrchestrationRunState state, ActionEntry? entry, string functionName, McpClientCallResult result)
    {
        if (entry is not null)
        {
            Note(state, () =>
            {
                var pending = result.Outcome == McpClientCallOutcome.RequiresConfirmation ? result.Pending : null;
                var merged = pending is not null && state.Actions.Holds(pending.Id);
                entry.PendingId = merged ? null : pending?.Id;
                state.Actions.Change(entry, call =>
                {
                    call.LibraryOutcome = result.Outcome.ToString();
                    if (merged)
                    {
                        call.Outcome = ActionCallOutcome.NotRun;
                        call.NotRunReason = ActionNotRunReason.SameAsWaitingCall;
                        return;
                    }

                    call.Outcome = StillRuns(state, functionName, result) ? ActionCallOutcome.MayHaveRun : ActionOutcomes.Of(result.Outcome, call.Reads);
                    call.ConfirmReason = pending?.Reason switch
                    {
                        McpClientConfirmReason.ToolPolicy => ActionConfirmReason.ToolPolicy,
                        McpClientConfirmReason.ForeignContentOutward => ActionConfirmReason.ForeignContentOutward,
                        _ => null,
                    };
                });
            });
        }

        return StoreAsync(state);
    }

    /// <summary>The owner decided on a card, before the library is asked to run or drop the call.</summary>
    public Task OwnerActedAsync(OrchestrationRunState state, Guid pendingId, bool approved)
    {
        Note(state, () => state.Actions.ChangePending(pendingId, call =>
        {
            call.OwnerAct = approved ? ActionOwnerAct.Approved : ActionOwnerAct.Declined;
            call.Outcome = approved ? ActionCallOutcome.MayHaveRun : ActionCallOutcome.NotRun;
        }));
        return StoreAsync(state);
    }

    /// <summary>What the owner's decision came to.</summary>
    public void Decided(OrchestrationRunState state, Guid pendingId, OwnerDecisionOutcome decision) => Note(state, () =>
    {
        if (!decision.Approved)
        {
            return;
        }

        var functionName = state.FunctionOf(pendingId);
        state.Actions.ChangePending(pendingId, call =>
        {
            call.LibraryOutcome = decision.Result?.Outcome.ToString() ?? call.LibraryOutcome;
            call.Outcome = decision switch
            {
                { Interruption: ConfirmationInterruption.MayHaveRun } => ActionCallOutcome.MayHaveRun,
                { Result: { } result } when functionName is not null && StillRuns(state, functionName, result) => ActionCallOutcome.MayHaveRun,
                { Result: { } result } => ActionOutcomes.Of(result.Outcome, call.Reads),
                _ => ActionCallOutcome.NotRun,
            };
        });
    });

    /// <summary>The loop's wait for a Dictor job of a direct call ended.</summary>
    public void JobEnded(OrchestrationRunState state, ActionEntry? entry, string functionName, JobWaitResult job) =>
        Change(state, entry, call => call.Outcome = OutcomeOfJob(state, functionName, job, call.Reads));

    /// <summary>The loop's wait for a Dictor job of a confirmed call ended.</summary>
    public void JobEnded(OrchestrationRunState state, Guid pendingId, string functionName, JobWaitResult job) =>
        Note(state, () => state.Actions.ChangePending(pendingId, call => call.Outcome = OutcomeOfJob(state, functionName, job, call.Reads)));

    /// <summary>What the model got of a direct call.</summary>
    public Task GivenAsync(OrchestrationRunState state, ActionEntry? entry, JsonObject forModel)
    {
        Change(state, entry, call => Given(call, forModel));
        return StoreAsync(state);
    }

    /// <summary>What the model got of a decided call.</summary>
    public void Given(OrchestrationRunState state, Guid pendingId)
    {
        Note(state, () =>
        {
            if (state.Slots.FirstOrDefault(slot => slot.PendingId == pendingId)?.Result is { } forModel)
            {
                state.Actions.ChangePending(pendingId, call => Given(call, forModel));
            }
        });
    }

    public Task StoreAsync(OrchestrationRunState state) => archive.SaveAsync(state);

    private static void Given(ActionCall call, JsonObject forModel)
    {
        call.Withheld = forModel[ToolResultForModel.OutcomeKey]?.GetValue<string>() == ToolResultForModel.WithheldOutcome
            || ToolResultForModel.IsPartlyWithheld(forModel);
        call.BroughtContent = ForeignSources.Of(forModel) is not null;
    }

    private static bool StillRuns(OrchestrationRunState state, string functionName, McpClientCallResult result) =>
        state.Toolset.AnswersDictorJob(functionName) && !state.Toolset.Reads(functionName) && DictorJobStatus.WorkingJobId(result) is not null;

    private static ActionCallOutcome OutcomeOfJob(OrchestrationRunState state, string functionName, JobWaitResult job, bool reads) => job.Notice switch
    {
        CallNoticeKind.OutcomeUnknown => ActionCallOutcome.MayHaveRun,
        CallNoticeKind.DoneReadInApp => ActionCallOutcome.Done,
        { } => ActionCallOutcome.AnsweredWithError,
        null => StillRuns(state, functionName, job.Result) ? ActionCallOutcome.MayHaveRun : ActionOutcomes.Of(job.Result.Outcome, reads),
    };

    private void Change(OrchestrationRunState state, ActionEntry? entry, Action<ActionCall> change)
    {
        if (entry is not null)
        {
            Note(state, () => state.Actions.Change(entry, change));
        }
    }

    private void Note(OrchestrationRunState state, Action note)
    {
        try
        {
            note();
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId}: a call could not be recorded ({ExceptionType})", state.Id, exception.GetType().Name);
        }
    }
}
