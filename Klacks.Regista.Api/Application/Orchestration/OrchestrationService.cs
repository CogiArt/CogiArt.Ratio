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
using Klacks.Regista.Api.Domain.Constants;
using Microsoft.Extensions.Options;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// Regista's orchestration loop for one owner request (scoped). A run offers the model (task <c>orchestration</c>) only the catalogue's
/// accepted tools, calls them through the library's run handle and gives the results back framed as untrusted and filtered by
/// <see cref="ToolResultForModel"/>; a call that needs the owner's click pauses the run until the owner decided on every waiting call of
/// the round. It never confirms a waiting call itself: the owner's confirmation route does that and hands the result to
/// <see cref="CompleteDecisionAsync"/>. Caps: rounds (no tools on the last one), tool calls, working time and tokens
/// (<see cref="RegistaOrchestrationOptions"/>). A failure of the model or of a call stops the run (never left working). Logs only run
/// ids, counts, outcomes and exception types, never a message or tool content.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner</param>
/// <param name="llms">The library's model resolution</param>
/// <param name="owner">The current owner</param>
/// <param name="store">The runs in memory</param>
/// <param name="options">The caps</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Ids, counts and outcomes only</param>
public sealed class OrchestrationService(
    IKcMcpClientService mcp, ILlmProviderFactory llms, ICurrentOwnerId owner, OrchestrationRunStore store,
    IOptions<RegistaOrchestrationOptions> options, TimeProvider clock, ILogger<OrchestrationService> logger)
{
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const int CharsPerToken = 4;
    private const string CallSeparator = "; ";
    private const string UnicodeEscapeFormat = "\\u{0:x4}";

    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };
    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private RegistaOrchestrationOptions Settings => options.Value;

    /// <param name="message">The owner's request</param>
    /// <param name="continueRunId">An earlier run whose conversation the model gets as history, or null</param>
    /// <param name="cancellationToken">The request's abort</param>
    public async Task<OrchestrationStart> StartAsync(string? message, Guid? continueRunId, CancellationToken cancellationToken)
    {
        var text = message?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > Settings.MaxMessageChars)
        {
            return new OrchestrationStart(null, OrchestrationRefusal.MessageInvalid);
        }

        using var lease = store.TryEnter(owner.Value);
        if (lease is null)
        {
            return new OrchestrationStart(null, OrchestrationRefusal.Busy);
        }

        List<LLMMessage> history = [];
        if (continueRunId is { } previousId)
        {
            if (store.Find(previousId, owner.Value) is not { } previous)
            {
                return new OrchestrationStart(null, OrchestrationRefusal.NotFound);
            }

            history = previous.HistorySnapshot(Settings.MaxHistoryMessages);
        }

        var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Refresh, cancellationToken);
        var run = mcp.BeginRun();
        var llm = await llms.ResolveForTaskAsync(RegistaLlmTaskKeys.Orchestration, cancellationToken);
        var notices = ConnectionNotices.Of(catalog).ToList();
        if (llm is null)
        {
            notices.Add(new ConnectionNotice(ConnectionNoticeKind.NoModel, string.Empty));
        }

        var state = new OrchestrationRunState(
            run.Id, owner.Value, OrchestrationToolset.From(catalog), OrchestrationSystemPrompt.Build(catalog, notices), notices, history, Now());
        state.AddMessage(RunMessageRole.Owner, text);
        state.NextMessage = text;
        store.Add(state);
        if (llm is null)
        {
            StopAndLog(state, OrchestrationStopReason.NoModel);
            return new OrchestrationStart(state.View(), OrchestrationRefusal.None);
        }

        await LoopAsync(state, run, llm, cancellationToken);
        return new OrchestrationStart(state.View(), OrchestrationRefusal.None);
    }

    /// <summary>The owner's run, or null.</summary>
    public RunView? Find(Guid runId) => store.Find(runId, owner.Value)?.View();

    /// <summary>
    /// Starts the owner's decision on a waiting call of a run: refused when the run or the call is unknown to this owner, or while another
    /// run of the owner works. The caller (the owner's confirmation route only) confirms or declines on <see cref="OrchestrationDecisionLease.Run"/>.
    /// </summary>
    /// <param name="runId">The run</param>
    /// <param name="pendingId">The waiting call</param>
    public OrchestrationDecisionStart BeginDecision(Guid runId, Guid pendingId)
    {
        var lease = store.TryEnter(owner.Value);
        if (lease is null)
        {
            return new OrchestrationDecisionStart(null, OrchestrationRefusal.Busy);
        }

        try
        {
            if (store.Find(runId, owner.Value) is not { } state || !state.IsWaitingFor(pendingId))
            {
                lease.Dispose();
                return new OrchestrationDecisionStart(null, OrchestrationRefusal.NotFound);
            }

            return new OrchestrationDecisionStart(new OrchestrationDecisionLease(state, mcp.FindRun(runId), pendingId, lease), OrchestrationRefusal.None);
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Records the owner's decision (the result of the confirmed call, filtered like every result, or a fixed "declined") and, once every
    /// waiting call of the round is decided, continues the run.
    /// </summary>
    /// <param name="lease">The decision started by <see cref="BeginDecision"/></param>
    /// <param name="decided">The model's result of the decision, built by <see cref="DecisionResult"/></param>
    /// <param name="cancellationToken">The request's abort</param>
    public async Task<RunView> CompleteDecisionAsync(
        OrchestrationDecisionLease lease, Func<string, JsonObject> decided, CancellationToken cancellationToken)
    {
        var state = lease.State;
        state.Resolve(lease.PendingId, decided);
        if (lease.Run is null)
        {
            StopAndLog(state, OrchestrationStopReason.RunExpired);
            return state.View();
        }

        if (state.HasUnresolvedSlots)
        {
            return state.View();
        }

        state.NextMessage = ToolResultForModel.Message(state.Slots.Select(slot => slot.Result!));
        state.BeginRound([]);
        var llm = await llms.ResolveForTaskAsync(RegistaLlmTaskKeys.Orchestration, cancellationToken);
        if (llm is null)
        {
            StopAndLog(state, OrchestrationStopReason.NoModel);
            return state.View();
        }

        state.Resume();
        await LoopAsync(state, lease.Run, llm, cancellationToken);
        return state.View();
    }

    /// <summary>
    /// The model's result of the owner's decision on one waiting call: approved with the library's result (filtered like every result),
    /// approved but interrupted or expired (fixed texts), or declined.
    /// </summary>
    /// <param name="approved">True when the owner approved</param>
    /// <param name="confirmed">The library's result of the confirmed call; null when declined, interrupted or the library's run expired</param>
    /// <param name="interrupted">True when the confirmed call threw before its result was known</param>
    public static Func<string, JsonObject> DecisionResult(bool approved, McpClientCallResult? confirmed, bool interrupted) =>
        name => (approved, confirmed, interrupted) switch
        {
            (false, _, _) => ToolResultForModel.Plain(name, ToolResultForModel.DeclinedOutcome, OrchestrationTexts.DeclinedByOwner),
            (true, _, true) => ToolResultForModel.Plain(name, ToolResultForModel.UnknownOutcome, OrchestrationTexts.ConfirmationOutcomeUnknown),
            (true, { } result, false) => ToolResultForModel.Of(name, result),
            _ => ToolResultForModel.Plain(name, McpClientCallOutcome.PendingNotFound.ToString(), McpClientCallTexts.PendingNotFound),
        };

    private async Task LoopAsync(OrchestrationRunState state, McpClientRun run, ConfiguredLlm llm, CancellationToken requestAborted)
    {
        var remaining = TimeSpan.FromSeconds(Settings.MaxRunSeconds) - state.ActiveTime;
        if (remaining <= TimeSpan.Zero)
        {
            StopAndLog(state, OrchestrationStopReason.TimeBudget);
            return;
        }

        var started = clock.GetTimestamp();
        using var budget = new CancellationTokenSource(remaining, clock);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(requestAborted, budget.Token);
        try
        {
            while (await RoundAsync(state, run, llm, linked.Token))
            {
            }
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested && !requestAborted.IsCancellationRequested)
        {
            state.Stop(OrchestrationStopReason.TimeBudget);
        }
        catch (OperationCanceledException) when (requestAborted.IsCancellationRequested)
        {
            state.Stop(OrchestrationStopReason.Cancelled);
        }
        catch (Exception exception)
        {
            logger.LogWarning("Orchestration run {RunId} failed with {ExceptionType}", state.Id, exception.GetType().Name);
            state.Stop(OrchestrationStopReason.ModelFailed);
        }
        finally
        {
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

        return new RoundSlot(name, null, ToolResultForModel.Of(name, result));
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
            "Orchestration run {RunId}: {Status} ({StopReason}) after {Rounds} rounds, {ToolCalls} tool calls, about {Tokens} tokens",
            state.Id, state.Status, state.StopReason, state.Rounds, state.ToolCalls, state.Tokens);
}
