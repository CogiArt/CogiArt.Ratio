// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.McpClient;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Service;
using Klacks.Regista.Api.Domain.Constants;
using Microsoft.Extensions.Options;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Regista's orchestration loop (scoped). The request side starts a run, reads it, cancels it and starts the owner's decision; the work
/// itself runs in the background through <see cref="OrchestrationRunner"/>, in a scope of its own, so the HTTP request no longer bounds a
/// run: its own caps do. A run offers the model (task <c>orchestration</c>) only the catalogue's accepted tools, calls them through the
/// library's run handle and gives the results back framed as untrusted and filtered by <see cref="ToolResultForModel"/>; a call that
/// needs the owner's click pauses the run until the owner decided on every waiting call of the round. It never confirms a waiting call
/// itself: the owner's confirmation route does that and hands the library's result to <see cref="ContinueDecision"/>. When a Pennino job
/// tool answers that its job still runs, the loop waits for it with Pennino's result tool itself (<see cref="PenninoJobStatus"/>), without
/// asking the model; those waits have their own cap. Caps: rounds (no tools on the last one), tool calls, job waits, working time and
/// tokens (<see cref="RegistaOrchestrationOptions"/>). A failure of the model or of a call stops the run (never left working). Logs only
/// run ids, counts, outcomes and exception types, never a message or tool content.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner</param>
/// <param name="connections">The library's connection list (the server names that tell which app a connection is)</param>
/// <param name="llms">The library's model resolution</param>
/// <param name="owner">The current owner</param>
/// <param name="store">The runs in memory</param>
/// <param name="runner">Works runs in the background</param>
/// <param name="options">The caps</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Ids, counts and outcomes only</param>
public sealed class OrchestrationService(
    IKcMcpClientService mcp, McpClientConnectionService connections, ILlmProviderFactory llms, ICurrentOwnerId owner,
    OrchestrationRunStore store, OrchestrationRunner runner, IOptions<RegistaOrchestrationOptions> options, TimeProvider clock,
    ILogger<OrchestrationService> logger)
{
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const int CharsPerToken = 4;
    private const string CallSeparator = "; ";
    private const string UnicodeEscapeFormat = "\\u{0:x4}";

    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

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
            runner.Launch(state, lease, (service, cancellation) => service.WorkAsync(state, cancellation));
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
            if (store.Find(runId, owner.Value) is not { } state || !state.TryBeginDecision(pendingId))
            {
                gate.Dispose();
                return new OrchestrationDecisionStart(null, OrchestrationRefusal.NotFound);
            }

            return new OrchestrationDecisionStart(new OrchestrationDecisionLease(state, mcp.FindRun(runId), pendingId, gate), OrchestrationRefusal.None);
        }
        catch
        {
            gate.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Continues the run in the background after the owner's decision: waits for a Pennino job the confirmed call started, records the
    /// result for the model (filtered like every result, or a fixed "declined") and, once every waiting call of the round is decided,
    /// works the next rounds. Answers at once with the run's view.
    /// </summary>
    /// <param name="lease">The decision started by <see cref="BeginDecisionAsync"/>; its gate passes to the background work</param>
    /// <param name="approved">True when the owner approved</param>
    /// <param name="confirmed">The library's result of the confirmed call; null when declined, interrupted or the library's run expired</param>
    /// <param name="interrupted">True when the confirmed call threw before its result was known</param>
    public RunView ContinueDecision(OrchestrationDecisionLease lease, bool approved, McpClientCallResult? confirmed, bool interrupted)
    {
        var state = lease.State;
        var pendingId = lease.PendingId;
        runner.Launch(
            state, lease.HandOver(), (service, cancellation) => service.DecidedAsync(state, pendingId, approved, confirmed, interrupted, cancellation));
        return state.View();
    }

    private Task WorkAsync(OrchestrationRunState state, CancellationToken cancellation) =>
        TimedAsync(state, cancellation, async token =>
        {
            var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Refresh, token);
            var apps = KnownAppConnections.From(await connections.ListAsync(token));
            var llm = await llms.ResolveForTaskAsync(RegistaLlmTaskKeys.Orchestration, token);
            var notices = ConnectionNotices.Of(catalog, apps).ToList();
            if (llm is null)
            {
                notices.Add(new ConnectionNotice(ConnectionNoticeKind.NoModel, string.Empty));
            }

            state.Prepare(OrchestrationToolset.From(catalog, apps), OrchestrationSystemPrompt.Build(catalog, notices), notices);
            if (llm is null)
            {
                state.Stop(OrchestrationStopReason.NoModel);
                return;
            }

            if (mcp.FindRun(state.Id) is not { } run)
            {
                state.Stop(OrchestrationStopReason.RunExpired);
                return;
            }

            while (await RoundAsync(state, run, llm, token))
            {
            }
        });

    private Task DecidedAsync(
        OrchestrationRunState state, Guid pendingId, bool approved, McpClientCallResult? confirmed, bool interrupted, CancellationToken cancellation) =>
        TimedAsync(state, cancellation, async token =>
        {
            var run = mcp.FindRun(state.Id);
            var result = confirmed;
            if (approved && run is not null && result is not null && state.FunctionOf(pendingId) is { } functionName)
            {
                result = await WaitForJobAsync(state, run, functionName, result, token);
            }

            state.Resolve(pendingId, DecisionResult(approved, result, interrupted));
            if (run is null)
            {
                state.Stop(OrchestrationStopReason.RunExpired);
                return;
            }

            if (state.HasUnresolvedSlots)
            {
                state.Await();
                return;
            }

            state.NextMessage = ToolResultForModel.Message(state.Slots.Select(slot => slot.Result!));
            state.BeginRound([]);
            var llm = await llms.ResolveForTaskAsync(RegistaLlmTaskKeys.Orchestration, token);
            if (llm is null)
            {
                state.Stop(OrchestrationStopReason.NoModel);
                return;
            }

            while (await RoundAsync(state, run, llm, token))
            {
            }
        });

    /// <summary>
    /// The model's result of the owner's decision on one waiting call: approved with the library's result (filtered like every result),
    /// approved but interrupted or expired (fixed texts), or declined.
    /// </summary>
    private static Func<string, JsonObject> DecisionResult(bool approved, McpClientCallResult? confirmed, bool interrupted) =>
        name => (approved, confirmed, interrupted) switch
        {
            (false, _, _) => ToolResultForModel.Plain(name, ToolResultForModel.DeclinedOutcome, OrchestrationTexts.DeclinedByOwner),
            (true, _, true) => ToolResultForModel.Plain(name, ToolResultForModel.UnknownOutcome, OrchestrationTexts.ConfirmationOutcomeUnknown),
            (true, { } result, false) => ToolResultForModel.Of(name, result),
            _ => ToolResultForModel.Plain(name, McpClientCallOutcome.PendingNotFound.ToString(), McpClientCallTexts.PendingNotFound),
        };

    private async Task TimedAsync(OrchestrationRunState state, CancellationToken cancellation, Func<CancellationToken, Task> work)
    {
        var remaining = TimeSpan.FromSeconds(Settings.MaxRunSeconds) - state.ActiveTime;
        if (remaining <= TimeSpan.Zero)
        {
            StopAndLog(state, OrchestrationStopReason.TimeBudget);
            return;
        }

        var started = clock.GetTimestamp();
        using var budget = new CancellationTokenSource(remaining, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, budget.Token);
        try
        {
            await work(linked.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            state.Stop(OrchestrationStopReason.Cancelled);
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            state.Stop(OrchestrationStopReason.TimeBudget);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId} failed with {ExceptionType}", state.Id, exception.GetType().Name);
            state.Stop(OrchestrationStopReason.ModelFailed);
        }
        finally
        {
            if (state.Status == OrchestrationRunStatus.Working)
            {
                state.Stop(cancellation.IsCancellationRequested ? OrchestrationStopReason.Cancelled : OrchestrationStopReason.ModelFailed);
            }

            state.ActiveTime += clock.GetElapsedTime(started);
            LogEnd(state);
        }
    }

    private async Task<bool> RoundAsync(OrchestrationRunState state, McpClientRun run, ConfiguredLlm llm, CancellationToken cancellationToken)
    {
        if (state.Tokens >= Settings.MaxRunTokens)
        {
            state.Stop(OrchestrationStopReason.TokenBudget);
            return false;
        }

        var lastRound = state.Rounds + 1 >= Settings.MaxRounds;
        var offerTools = !lastRound && state.ToolCalls < Settings.MaxToolCallsPerRun;
        var request = new LLMProviderRequest
        {
            SystemPrompt = state.SystemPrompt,
            ConversationHistory = state.HistoryForRequest(),
            Message = state.NextMessage ?? string.Empty,
            ModelId = llm.ApiModelId,
            MaxTokens = Settings.MaxOutputTokens,
            AvailableFunctions = offerTools ? state.Toolset.Functions.ToList() : [],
        };
        var response = await llm.Provider.ProcessAsync(request, cancellationToken);
        state.Rounds++;
        state.Tokens += Math.Max(response.Usage.TotalTokens, Estimate(request, response));
        cancellationToken.ThrowIfCancellationRequested();
        if (!response.Success)
        {
            state.Stop(OrchestrationStopReason.ModelFailed);
            return false;
        }

        var content = response.Content?.Trim() ?? string.Empty;
        var calls = offerTools ? response.FunctionCalls : [];
        if (calls.Count == 0)
        {
            if (content.Length > 0)
            {
                state.AddHistory(UserRole, request.Message);
                state.AddHistory(AssistantRole, content);
                state.Answer(content);
            }
            else
            {
                state.Stop(response.FunctionCalls.Count > 0 && !offerTools ? OrchestrationStopReason.RoundLimit : OrchestrationStopReason.ModelFailed);
            }

            return false;
        }

        if (content.Length > 0)
        {
            state.AddMessage(RunMessageRole.Assistant, content);
        }

        state.AddHistory(UserRole, request.Message);
        state.AddHistory(AssistantRole, WithCalls(content, calls));
        state.NextMessage = null;
        var slots = new List<RoundSlot>();
        foreach (var call in calls)
        {
            slots.Add(await CallAsync(state, run, call, cancellationToken));
        }

        state.BeginRound(slots);
        if (state.HasUnresolvedSlots)
        {
            state.Await();
            return false;
        }

        state.NextMessage = ToolResultForModel.Message(slots.Select(slot => slot.Result!));
        state.BeginRound([]);
        return true;
    }

    private async Task<RoundSlot> CallAsync(OrchestrationRunState state, McpClientRun run, LLMFunctionCall call, CancellationToken cancellationToken)
    {
        var name = call.FunctionName;
        if (!state.Toolset.Offers(name))
        {
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, OrchestrationTexts.UnknownFunction));
        }

        if (state.ToolCalls >= Settings.MaxToolCallsPerRun)
        {
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, OrchestrationTexts.ToolBudgetReached));
        }

        state.ToolCalls++;
        var arguments = JsonSerializer.SerializeToNode(call.Parameters);
        var result = await run.CallToolAsync(name, arguments, cancellationToken);
        if (result is { Outcome: McpClientCallOutcome.RequiresConfirmation, Pending: { } pending })
        {
            state.AddPending(Card(pending));
            return new RoundSlot(name, pending.Id, null);
        }

        return new RoundSlot(name, null, ToolResultForModel.Of(name, await WaitForJobAsync(state, run, name, result, cancellationToken)));
    }

    /// <summary>
    /// While the result of a Pennino job tool says its job still runs, calls that connection's result tool with the job id (Regista builds
    /// the arguments; only the GUID comes from the result), after a short pause, until the job ended, the wait cap is used or a wait does
    /// not answer (then the model gets the last "working" result with its job id). Waits count against
    /// <see cref="RegistaOrchestrationOptions.MaxJobWaitCalls"/> only, never against the tool calls or rounds.
    /// </summary>
    private async Task<McpClientCallResult> WaitForJobAsync(
        OrchestrationRunState state, McpClientRun run, string functionName, McpClientCallResult result, CancellationToken cancellationToken)
    {
        if (state.Toolset.JobWaitKey(functionName) is not { } waitKey)
        {
            return result;
        }

        while (PenninoJobStatus.WorkingJobId(result) is { } jobId && state.JobWaits < Settings.MaxJobWaitCalls)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(Settings.JobWaitPauseMilliseconds), clock, cancellationToken);
            state.JobWaits++;
            var next = await run.CallToolAsync(waitKey, new JsonObject { [PenninoJobProtocol.JobIdKey] = jobId.ToString() }, cancellationToken);
            if (next.Outcome is not (McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError))
            {
                return result;
            }

            result = next;
        }

        return result;
    }

    private static PendingConfirmationView Card(McpClientPendingCall pending) =>
        new(pending.Id, pending.ConnectionName, pending.ToolName, pending.Title, Visible(pending.Arguments.ToJsonString(Readable)), pending.ExpiresUtc);

    private static string Visible(string text)
    {
        var shown = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.GetUnicodeCategory(character) == UnicodeCategory.Format)
            {
                shown.AppendFormat(CultureInfo.InvariantCulture, UnicodeEscapeFormat, (int)character);
            }
            else
            {
                shown.Append(character);
            }
        }

        return shown.ToString();
    }

    private static string WithCalls(string content, IEnumerable<LLMFunctionCall> calls)
    {
        var listing = string.Join(CallSeparator, calls.Select(call => call.FunctionName + " " + JsonSerializer.Serialize(call.Parameters, Compact)));
        var line = string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.ToolCallsLine, listing);
        return content.Length == 0 ? line : content + Environment.NewLine + line;
    }

    private static int Estimate(LLMProviderRequest request, LLMProviderResponse response)
    {
        var chars = request.SystemPrompt.Length + request.Message.Length + request.ConversationHistory.Sum(message => message.Content.Length)
            + (response.Content?.Length ?? 0)
            + JsonSerializer.Serialize(request.AvailableFunctions, Compact).Length;
        return chars / CharsPerToken;
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;

    private void StopAndLog(OrchestrationRunState state, OrchestrationStopReason reason)
    {
        state.Stop(reason);
        LogEnd(state);
    }

    private void LogEnd(OrchestrationRunState state) =>
        logger.LogInformation(
            "Orchestration run {RunId}: {Status} ({StopReason}) after {Rounds} rounds, {ToolCalls} tool calls, {JobWaits} job waits, about {Tokens} tokens",
            state.Id, state.Status, state.StopReason, state.Rounds, state.ToolCalls, state.JobWaits, state.Tokens);
}
