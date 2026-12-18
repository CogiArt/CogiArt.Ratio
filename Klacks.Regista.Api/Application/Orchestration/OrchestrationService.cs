// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.McpClient;
using Klacks.Common.Api.McpClient.Run;
using Microsoft.Extensions.Options;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Regista's orchestration, request side (scoped): starts a run, reads it from a message cursor, cancels it, starts the owner's decision
/// on a waiting call and hands the decision's outcome on. The work itself is <see cref="OrchestrationRunLoop"/>, run in the background by
/// <see cref="OrchestrationRunner"/> in a scope of its own, so the HTTP request no longer bounds a run: its own caps do. It never
/// confirms a waiting call itself: the owner's confirmation route does that and hands the library's result to
/// <see cref="ContinueDecision"/>.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner (begins and finds the library's runs)</param>
/// <param name="owner">The current owner</param>
/// <param name="store">The runs in memory</param>
/// <param name="runner">Works runs in the background</param>
/// <param name="options">The caps</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Ids only</param>
public sealed class OrchestrationService(
    IKcMcpClientService mcp, ICurrentOwnerId owner, OrchestrationRunStore store, OrchestrationRunner runner,
    IOptions<RegistaOrchestrationOptions> options, TimeProvider clock, ILogger<OrchestrationService> logger)
{
    private RegistaOrchestrationOptions Settings => options.Value;

    /// <summary>Takes the owner's request and starts its run in the background; answers at once with the run's view (status Working).</summary>
    /// <param name="message">The owner's request</param>
    /// <param name="continueRunId">An earlier run whose conversation the model gets as history, or null</param>
    public async Task<OrchestrationStart> StartAsync(string? message, Guid? continueRunId)
    {
        var text = message?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > Settings.MaxMessageChars)
        {
            return new OrchestrationStart(null, OrchestrationRefusal.MessageInvalid);
        }

        var lease = await store.TryEnterAsync(owner.Value);
        if (lease is null)
        {
            return new OrchestrationStart(null, OrchestrationRefusal.Busy);
        }

        var launched = false;
        try
        {
            List<LLMMessage> history = [];
            if (continueRunId is { } previousId)
            {
                if (store.Find(previousId, owner.Value) is not { } previous)
                {
                    return new OrchestrationStart(null, OrchestrationRefusal.NotFound);
                }

                history = previous.HistorySnapshot(Settings.MaxHistoryMessages);
            }

            var state = new OrchestrationRunState(mcp.BeginRun().Id, owner.Value, history, Now());
            state.AddMessage(RunMessageRole.Owner, text);
            state.NextMessage = text;
            store.Add(state);
            runner.Launch(state, lease, (loop, cancellation) => loop.WorkAsync(state, cancellation));
            launched = true;
            return new OrchestrationStart(state.View(), OrchestrationRefusal.None);
        }
        finally
        {
            if (!launched)
            {
                lease.Dispose();
            }
        }
    }

    /// <summary>The owner's run from the cursor on, or null.</summary>
    /// <param name="runId">The run</param>
    /// <param name="after">How many messages the reader already has</param>
    public RunView? Find(Guid runId, int after) => store.Find(runId, owner.Value)?.View(after);

    /// <summary>The owner's cancel of a run: see <see cref="OrchestrationRunState.Cancel"/>. Null when the run is unknown to this owner.</summary>
    /// <param name="runId">The run</param>
    public RunView? Cancel(Guid runId)
    {
        if (store.Find(runId, owner.Value) is not { } state)
        {
            return null;
        }

        if (state.Cancel())
        {
            logger.LogInformation("Orchestration run {RunId}: cancel requested by the owner", state.Id);
        }

        return state.View();
    }

    /// <summary>
    /// Starts the owner's decision on a waiting call of a run: refused when the run or the call is unknown to this owner or already being
    /// decided, or while another run of the owner works. The caller (the owner's confirmation route only) confirms or declines on
    /// <see cref="OrchestrationDecisionLease.Run"/> and then hands the outcome to <see cref="ContinueDecision"/>.
    /// </summary>
    /// <param name="runId">The run</param>
    /// <param name="pendingId">The waiting call</param>
    public async Task<OrchestrationDecisionStart> BeginDecisionAsync(Guid runId, Guid pendingId)
    {
        var gate = await store.TryEnterAsync(owner.Value);
        if (gate is null)
        {
            return new OrchestrationDecisionStart(null, OrchestrationRefusal.Busy);
        }

        try
        {
            if (store.Find(runId, owner.Value) is not { } state || state.TryBeginDecision(pendingId) is not { } pending)
            {
                gate.Dispose();
                return new OrchestrationDecisionStart(null, OrchestrationRefusal.NotFound);
            }

            return new OrchestrationDecisionStart(new OrchestrationDecisionLease(state, mcp.FindRun(runId), pending, gate), OrchestrationRefusal.None);
        }
        catch
        {
            gate.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Continues the run in the background after the owner's decision: first records the owner's notice about the call (unknown outcome,
    /// not run with its confirmation used up, or refused; see <see cref="CallNotices.OfDecision"/>), so it is in the view this route
    /// answers with and stays even when a cancel stops the run; then the background work waits for a Pennino job the confirmed call
    /// started, records the result for the model and, once every waiting call of the round is decided, works the next rounds. Answers
    /// at once with the run's view.
    /// </summary>
    /// <param name="lease">The decision started by <see cref="BeginDecisionAsync"/>; its gate passes to the background work</param>
    /// <param name="decision">The owner's decision and what it came to</param>
    public RunView ContinueDecision(OrchestrationDecisionLease lease, OwnerDecisionOutcome decision)
    {
        var state = lease.State;
        var pending = lease.Pending;
        if (CallNotices.OfDecision(pending, decision) is { } notice)
        {
            state.AddCallNotice(notice);
        }

        runner.Launch(state, lease.HandOver(), (loop, cancellation) => loop.DecidedAsync(state, pending, decision, cancellation));
        return state.View();
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
