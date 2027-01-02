// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Preferences;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Ratio's orchestration loop (scoped, one piece of background work of <see cref="OrchestrationRunner"/>, never a request). A run
/// offers the model (task <c>orchestration</c>) only the catalogue's accepted tools, calls them through the library's run handle of this
/// scope and gives the results back framed as untrusted and filtered by <see cref="ToolResultForModel"/>; a call that needs the owner's
/// click pauses the run until the owner decided on every waiting call of the round. When a Dictor job tool answers that its job still
/// runs, the loop waits for it with Dictor's result tool itself (<see cref="DictorJobStatus"/>), without asking the model; those waits
/// have their own cap. Caps: rounds (no tools on the last one), tool calls, job waits, working time and tokens
/// (<see cref="RatioOrchestrationOptions"/>). A failure of the model or of a call stops the run (never left working). Logs only run
/// ids, counts, outcomes and exception types, never a message or tool content. At run start the owner's active items are read: the
/// always-on ones (preference, rule) go into the system prompt, the project and decision items only when the selection chose them
/// from the owner's speech of the conversation: by keyword (<see cref="MemorySelection"/>) and, when not all are sent, offered by
/// meaning (<see cref="MemoryMeaningRecall"/>, <see cref="MemorySelectionMerge"/>; second block). The use of every item in the
/// prompt is noted except of those that are only sent along or only offered; when the memory cannot be read or the
/// selection fails, the run works without both blocks. Every attempted call is noted in the content-free record of actions
/// (<see cref="ActionRecorder"/>), which never changes or stops the run.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner</param>
/// <param name="connections">The library's connection list (the server names that tell which app a connection is)</param>
/// <param name="llms">The library's model resolution</param>
/// <param name="memory">The owner's memory (its active items at run start)</param>
/// <param name="runs">The runs in memory (the owner's earlier messages of the conversation, for the keyword selection)</param>
/// <param name="recall">The meaning search before the run</param>
/// <param name="use">Notes the use of the items in the prompt</param>
/// <param name="preferences">The UI language the owner chose, for the conversation skills</param>
/// <param name="options">The caps and the switch of the conversation skills</param>
/// <param name="clock">The time source</param>
/// <param name="aboutMe">The owner's details at the house, only the kinds Ratio asks for</param>
/// <param name="scopes">A scope of its own for reading a tool's stored state as it is now</param>
/// <param name="actions">The record of actions</param>
/// <param name="logger">Ids, counts and outcomes only</param>
/// <param name="retention">How long conversations live, as the skills say it</param>
/// <param name="pairing">Whether Ratio is paired with the house, which holds «About me»</param>
public sealed class OrchestrationRunLoop(
    IKcMcpClientService mcp, McpClientConnectionService connections, ILlmProviderFactory llms, IMemoryStore memory, OrchestrationRunStore runs,
    MemoryMeaningRecall recall, IMemoryUse use, IOwnerPreferenceRepository preferences, IOptions<RatioOrchestrationOptions> options, TimeProvider clock,
    IAboutMeReader aboutMe, IServiceScopeFactory scopes, ActionRecorder actions, ILogger<OrchestrationRunLoop> logger, IConversationRetention retention,
    AppLinkPairingService pairing, WaitingToolReader waitingTools)
{
    private const string UserRole = "user";
    private const string AssistantRole = "assistant";
    private const string CallSeparator = "; ";

    private static readonly JsonSerializerOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };


    private RatioOrchestrationOptions Settings => options.Value;

    /// <summary>Prepares a new run (catalogue, connections, model, system prompt) and works its rounds.</summary>
    /// <param name="state">The run</param>
    /// <param name="cancellation">The run's cancellation</param>
    public Task WorkAsync(OrchestrationRunState state, CancellationToken cancellation) =>
        TimedAsync(state, cancellation, async token =>
        {
            var memoryItems = await ReadActiveItemsAsync(state, token);
            var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Refresh, token);
            var apps = KnownAppConnections.From(await connections.ListAsync(token));
            var llm = await llms.ResolveForTaskAsync(RatioLlmTaskKeys.Orchestration, token);
            var notices = ConnectionNotices.Of(catalog, apps, await waitingTools.ReadAsync(catalog, token)).ToList();
            if (llm is null)
            {
                notices.Add(new ConnectionNotice(ConnectionNoticeKind.NoModel, string.Empty));
            }

            var details = await aboutMe.ReadAsync(fresh: false, token);
            var selected = await SelectMemoryAsync(state, memoryItems, details, llm, token);
            state.ReadRemembered(selected.IncludesPastedItem);
            var skills = await SkillsAsync(state, llm, details, token);
            var toolset = OrchestrationToolset.From(catalog, apps);
            var ownerDetails = OwnerDetailsBlock.Build(details, RatioAboutMe.Requested);
            state.Prepare(
                toolset,
                OrchestrationSystemPrompt.Build(catalog, notices, selected.AlwaysOnTexts, selected.SelectedBlock, state.HistoryCut, skills, toolset.OffersWeather, ownerDetails, selected.FactsBlock, toolset.OffersSearch,
                    PromptDay.Of(state.StartedUtc, clock.LocalTimeZone), state.OwnerSegments.Any(segment => segment.Heard), toolset.OffersWarnings,
                    ConnectionNotices.WeatherWaits(notices, apps)) + PagePlaces(state), notices, selected.ActiveItems,
                selected.SelectionCapped, selected.PastedKeywordsSkipped,
                (selected.ActionTexts ?? ActionPromptTexts.None) with
                {
                    OwnerDetails = RatioAboutMe.Requested.SelectMany(details.AllOf).ToList(),
                }, selected.SearchSentenceUsed);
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

            // Text of pasted origin out of the memory is in the prompt: the library has to know before the first call.
            if (state.ForeignContent)
            {
                run.MarkForeignContent();
            }

            await NoteUseAsync(state, selected, token);

            while (await RoundAsync(state, run, llm, token))
            {
            }
        });

    /// <summary>
    /// Continues a run after the owner's decision: waits for a Dictor job the confirmed call started, records the result for the model
    /// (filtered like every result, the fixed notice of an unknown outcome, or a fixed "declined") and, once every waiting
    /// call of the round is decided, works the next rounds. The owner's notice about the call was recorded before (see
    /// <see cref="CallNotices.OfDecision"/>), so a cancel that stops the run here does not hide it.
    /// </summary>
    /// <param name="state">The run, working again since the decision began</param>
    /// <param name="pending">The card of the decided call</param>
    /// <param name="decision">The owner's decision and what it came to</param>
    /// <param name="cancellation">The run's cancellation</param>
    public Task DecidedAsync(
        OrchestrationRunState state, PendingConfirmationView pending, OwnerDecisionOutcome decision, CancellationToken cancellation) =>
        TimedAsync(state, cancellation, async token =>
        {
            var pendingId = pending.Id;
            var run = mcp.FindRun(state.Id);
            var result = decision.Result;
            if (result is not null && state.FunctionOf(pendingId) is { } decided)
            {
                NoteNames(state, decided, result);
            }

            JobWaitResult? job = null;
            string? functionName = null;
            if (decision.Approved && run is not null && result is not null && (functionName = state.FunctionOf(pendingId)) is not null)
            {
                job = await WaitForJobAsync(state, run, functionName, result, token);
                result = job.Result;
                NoteJob(state, functionName, pending.ConnectionName, job);
                actions.JobEnded(state, pendingId, functionName, job);
                if (job.Notice is null && CallNotices.OfDecision(pending, decision) is null && !state.Toolset.ReadsWarnings(functionName))
                {
                    var withheld = AddLine(state, functionName, result.ConnectionName ?? pending.ConnectionName, result);
                    AddDraftNote(state, functionName, result, withheld);
                    AddReadNote(state, functionName, result, withheld);
                }
            }

            var unknown = job?.Notice == CallNoticeKind.OutcomeUnknown;
            Func<string, JsonObject> forModel = job?.Notice == CallNoticeKind.DoneReadInApp
                ? ToolResultForModel.DoneTooLong
                : DecisionResult(
                    decision with { Result = result, Interruption = unknown ? ConfirmationInterruption.MayHaveRun : decision.Interruption },
                    pending.ConnectionName, state.Toolset);
            state.Resolve(pendingId, forModel);
            actions.Given(state, pendingId);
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

            state.ReadResults(state.Slots.Select(slot => slot.Result!));
            state.NextMessage = ToolResultForModel.Message(state.Slots.Select(slot => slot.Result!));
            state.BeginRound([]);
            var llm = await llms.ResolveForTaskAsync(RatioLlmTaskKeys.Orchestration, token);
            if (llm is null)
            {
                state.Stop(OrchestrationStopReason.NoModel);
                return;
            }

            while (await RoundAsync(state, run, llm, token))
            {
            }
        });

    /// <summary>A call's result as the model gets it; a Dictor job tool's one also names its order or running job.</summary>
    private static JsonObject ForModel(string functionName, McpClientCallResult result, OrchestrationToolset toolset)
    {
        if (toolset.ReadsWarnings(functionName))
        {
            return ToolResultForModel.WarningsShown(functionName);
        }

        var forModel = ToolResultForModel.Of(functionName, result, toolset.OfDictor(functionName), toolset.SearchesOwn(functionName));
        return toolset.AnswersDictorJob(functionName) ? DictorOrderReference.Add(forModel, result) : forModel;
    }

    /// <summary>
    /// The model's result of the owner's decision on one waiting call: declined, approved but interrupted after which it may have run
    /// (the library's fixed notice only), approved with the library's result (filtered like every result), or no result (the library's
    /// run expired, or the owner cancelled before the call left Ratio, which stops the run anyway).
    /// </summary>
    private static Func<string, JsonObject> DecisionResult(OwnerDecisionOutcome decision, string app, OrchestrationToolset toolset) =>
        name => decision switch
        {
            { Approved: false } => ToolResultForModel.Plain(name, ToolResultForModel.DeclinedOutcome, OrchestrationTexts.DeclinedByOwner),
            { Interruption: ConfirmationInterruption.MayHaveRun } => ToolResultForModel.OutcomeUnknown(name, app),
            { Result: { } result } => ForModel(name, result, toolset),
            _ => ToolResultForModel.Plain(name, McpClientCallOutcome.PendingNotFound.ToString(), McpClientCallTexts.PendingNotFound),
        };

    /// <summary>
    /// The conversation skills of this run, or empty: only when they are switched on, the conversation holds nothing foreign so far and
    /// the owner's stored UI language is German. The prompt of a run is never rebuilt, so foreign text that arrives later in the run
    /// takes them away only from the next run on.
    /// </summary>
    private async Task<string> SkillsAsync(
        OrchestrationRunState state, ConfiguredLlm? llm, AboutMeDetails details, CancellationToken cancellationToken)
    {
        if (!Settings.ConversationSkills || state.ForeignContent
            || (await preferences.FindAsync(state.OwnerId, cancellationToken))?.UiLanguage != UiLanguages.De)
        {
            return string.Empty;
        }

        var conversation = runs.Conversation(state.OwnerId, state.ConversationId);
        var offerSeen = runs.AllConversations(state.OwnerId).SelectMany(held => held).SelectMany(run => run.Answers()).Any(ConversationSkills.HoldsOffer);
        var paired = await pairing.IsPairedAsync(cancellationToken);
        var button = paired && await OffersAboutMeAsync(state, conversation, details, cancellationToken);
        return ConversationSkills.Build(offerSeen, llm?.ProviderName, Settings.EmergencyNumbers, retention.Days, paired, button);
    }

    // As the card below the conversation will be offered once Ratio asks no more; without the memory the skills promise none.
    private async Task<bool> OffersAboutMeAsync(
        OrchestrationRunState state, IReadOnlyList<OrchestrationRunState> conversation, AboutMeDetails details, CancellationToken cancellationToken)
    {
        try
        {
            var facts = await ConversationWords.FactsAsync(conversation, memory, state.OwnerId, state.ConversationId, cancellationToken);
            return AboutMeOffer.Adds(ConversationWords.Messages(conversation), facts, ConversationWords.LeftToAboutMe(conversation), details);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Run {RunId}: the memory could not be read for About me ({ExceptionType})", state.Id, exception.GetType().Name);
            return false;
        }
    }

    /// <summary>The owner's active items, or null when the memory cannot be read (the run works on without them; never fails because of it).</summary>
    private async Task<IReadOnlyList<MemoryItem>?> ReadActiveItemsAsync(OrchestrationRunState state, CancellationToken cancellationToken)
    {
        try
        {
            return await memory.ActiveItemsAsync(state.OwnerId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Orchestration run {RunId}: memory not available ({ExceptionType})", state.Id, exception.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// Splits the owner's active items into the always-on texts and the selection of the conversation's speech. When the memory
    /// could not be read or the selection throws, both blocks are left out and the run view says the memory was not available.
    /// </summary>
    private async Task<SelectedMemory> SelectMemoryAsync(
        OrchestrationRunState state, IReadOnlyList<MemoryItem>? items, AboutMeDetails details, ConfiguredLlm? llm,
        CancellationToken cancellationToken)
    {
        if (items is null)
        {
            return SelectedMemory.Unavailable;
        }

        try
        {
            var always = items.Where(item => !MemoryKinds.IsAnchored(item.Kind) && !item.IsOwnerFact).ToList();
            var facts = MemoryFactsBlock.Build(items.Where(item => item.IsOwnerFact && !AboutOwnerFields.AtHouse(details, item.AboutField)).ToList(), clock.LocalTimeZone);
            var everything = items.Count <= MemoryLimits.SendAllMaxItems
                ? MemorySendAll.Build(
                    items, MemorySelection.Select(items, runs.ConversationOwnerMessages(state), MemoryLimits.SendAllMaxItems).Matches,
                    always.Sum(item => MemoryPromptBlock.Entry(item).Length) + facts.Text.Length, clock.LocalTimeZone)
                : null;
            var (block, capped, sentenceUsed) = everything is null
                ? await SelectAsync(state, items, llm, cancellationToken)
                : (everything, false, false);
            var views = always.Select(item => new ActiveItemView(item.Id, item.Text, item.OriginQuote, item.Kind, []))
                .Concat(facts.Included.Select(item => new ActiveItemView(item.Id, item.Text, item.OriginQuote, item.Kind, [], IsFact: true)))
                .Concat(block.Included.Select(match => new ActiveItemView(match.Item.Id, match.Item.Text, match.Item.OriginQuote, match.Item.Kind, match.MatchedKeywords, match.ByMeaning)))
                .ToList();
            var skipped = MemoryPastedHint.AnySkipped(items, state.OwnerSegments, block.Included.Select(match => match.Item.Id).ToHashSet());
            var pasted = always.Concat(facts.Included).Concat(block.Included.Select(match => match.Item)).Any(item => MemoryOrigins.IsPasted(item.Origin));
            var inPrompt = always.Concat(facts.Included).Concat(block.Included.Select(match => match.Item)).ToList();
            var quoted = block.Included.Select(match => match.Item).ToList();
            return new SelectedMemory(
                always.Select(MemoryPromptBlock.Entry).ToList(), block.Text, views, capped, skipped, pasted, facts.Text,
                SentAlong(facts.Included, block.Included),
                new ActionPromptTexts(PromptTexts(inPrompt, quoted, pasted: false), PromptTexts(inPrompt, quoted, pasted: true), []), sentenceUsed);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Orchestration run {RunId}: memory selection failed ({ExceptionType})", state.Id, exception.GetType().Name);
            return SelectedMemory.Unavailable;
        }
    }

    /// <summary>The texts of the items in the prompt of one origin; only the selected block also shows an item's quote.</summary>
    private static List<string> PromptTexts(IReadOnlyList<MemoryItem> inPrompt, IReadOnlyList<MemoryItem> quoted, bool pasted) =>
        inPrompt.Where(item => MemoryOrigins.IsPasted(item.Origin) == pasted)
            .SelectMany(item => quoted.Contains(item) ? new[] { item.Text, item.OriginQuote } : [item.Text])
            .ToList();

    private async Task<(MemorySelectedBlockResult Block, bool Capped, bool SentenceUsed)> SelectAsync(
        OrchestrationRunState state, IReadOnlyList<MemoryItem> items, ConfiguredLlm? llm, CancellationToken cancellationToken)
    {
        var byKeyword = MemorySelection.Select(items, runs.ConversationOwnerMessages(state), MemoryLimits.AnchoredMaxActive);
        var (first, second, sentenceUsed) = items.Any(item => MemoryKinds.IsAnchored(item.Kind))
            ? await recall.FindAsync(
                state.OwnerId, runs.ConversationOwnerMessages(state), items, runs.ConversationAnsweredOwnerMessages(state), llm,
                cancellationToken)
            : ([], [], false);
        var selection = MemorySelectionMerge.WithMeaning(byKeyword, first, second, items, MemoryLimits.SelectedMaxItems);
        var block = MemorySelectedBlock.Build(selection.Matches, MemoryLimits.OfferBlockMaxChars, clock.LocalTimeZone);
        return (block, selection.Capped || block.Capped, sentenceUsed);
    }

    private static List<Guid> SentAlong(IReadOnlyList<MemoryItem> facts, IReadOnlyList<MemorySelectionMatch> selected) =>
        facts.Select(item => item.Id)
            .Concat(selected.Where(match => match.MatchedKeywords.Count == 0).Select(match => match.Item.Id))
            .ToList();

    /// <summary>Notes which items went into the prompt; a failure is only logged.</summary>
    private async Task NoteUseAsync(OrchestrationRunState state, SelectedMemory selected, CancellationToken cancellationToken)
    {
        try
        {
            await use.NoteAsync(state.OwnerId, selected.ActiveItems?.Select(item => item.Id).Except(selected.SentAlong ?? []).ToList() ?? [], cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Orchestration run {RunId}: memory use not noted ({ExceptionType})", state.Id, exception.GetType().Name);
        }
    }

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
        var lastRound = state.Rounds + 1 >= Settings.MaxRounds;
        var offerTools = !lastRound && state.ToolCalls < Settings.MaxToolCallsPerRun;
        var request = new LLMProviderRequest
        {
            SystemPrompt = state.SystemPrompt,
            ConversationHistory = state.HistoryForRequest(),
            Message = state.NextMessage ?? string.Empty,
            ModelId = llm.ApiModelId,
            MaxTokens = Settings.MaxOutputTokens,
            AvailableFunctions = offerTools ? Offered(state) : [],
        };
        // Before sending: what was used plus a rough size of this request.
        if (state.Tokens + Estimate(request, null) > Settings.MaxRunTokens)
        {
            state.Stop(OrchestrationStopReason.TokenBudget);
            return false;
        }

        var response = await llm.Provider.ProcessAsync(request, cancellationToken);
        state.Rounds++;
        state.Tokens += Math.Max(response.Usage.TotalTokens, Estimate(request, response.Content));
        cancellationToken.ThrowIfCancellationRequested();
        if (!response.Success)
        {
            state.Stop(response.ValuesUnknown ? OrchestrationStopReason.OwnValuesUnknown : OrchestrationStopReason.ModelFailed);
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

        state.ReadResults(slots.Select(slot => slot.Result!));
        state.NextMessage = ToolResultForModel.Message(slots.Select(slot => slot.Result!));
        state.BeginRound([]);
        return true;
    }

    /// <summary>
    /// Without the owner's click a tool of Visus, or of a connection no setup made as one of Ratio's apps, is called only when it takes no
    /// input and the call brings none. Every other such call goes to the library only when the library stores it as a card: the tool is set to ask, or the run carries foreign text and the
    /// connection reaches outside. The stored state is read now, in a scope of its own, not as this run read it at its start.
    /// </summary>
    private async Task<CallLineKind?> RefusalAsync(
        OrchestrationRunState state, McpClientRun run, LLMFunctionCall call, CancellationToken cancellationToken)
    {
        var functionName = call.FunctionName;
        if (!state.Toolset.OfVisus(functionName) && state.Toolset.OfOwnApp(functionName))
        {
            return null;
        }

        await using var scope = scopes.CreateAsyncScope();
        var catalog = await scope.ServiceProvider.GetRequiredService<IKcMcpClientService>()
            .GetCatalogAsync(McpClientCatalogMode.Stored, cancellationToken);
        if (catalog.Tools.FirstOrDefault(candidate => string.Equals(candidate.ToolKey, functionName, StringComparison.Ordinal)) is not { } tool)
        {
            return CallLineKind.NotAsked;
        }

        if (tool.Policy == McpClientToolPolicy.Confirm || (call.Parameters.Count == 0 && ToolInput.TakesNone(tool.InputSchema)))
        {
            return null;
        }

        var stored = await scope.ServiceProvider.GetRequiredService<McpClientConnectionService>().ListAsync(cancellationToken);
        var connection = stored.FirstOrDefault(candidate => candidate.Id == tool.ConnectionId);
        return run.ForeignContent && connection is { ReachesOutside: true } ? null : CallLineKind.NeedsAsk;
    }

    /// <summary>Keeps the names beside an answer for the owner; the model never gets them.</summary>
    private static void NoteNames(OrchestrationRunState state, string functionName, McpClientCallResult result)
    {
        if (result.ReadableNames is { } names && state.Toolset.GivesNames(functionName))
        {
            state.AddNames(names.Values);
        }
    }

    /// <summary>
    /// Runs one call of the model. A reading of the official warnings ends in a line of its own for every end that the program alone shows:
    /// no notice, no line out of the generic path.
    /// </summary>
    private static string PagePlaces(OrchestrationRunState state) =>
        state.PageReach is { } reach && OpenPageTool.Places(reach, state.PageRoles) is { Length: > 0 } places ? Environment.NewLine + places : string.Empty;

    private static List<LLMFunction> Offered(OrchestrationRunState state)
    {
        var functions = state.Toolset.Functions.ToList();
        if (state.PageReach is { } reach && OpenPageTool.Function(reach, state.PageRoles) is { } open)
        {
            functions.Add(open);
        }

        return functions;
    }

    private static JsonObject ShowPage(OrchestrationRunState state, LLMFunctionCall call)
    {
        var (outcome, text) = OpenPageTool.Read(call.Parameters) is not { } page ? (ToolResultForModel.RefusedOutcome, OrchestrationTexts.PageUnknown)
            : !OpenPageTool.Reaches(state.PageReach!.Value, page, state.PageRoles) ? (ToolResultForModel.RefusedOutcome, OrchestrationTexts.PageUnreachable)
            : !state.WishPage(page) ? (ToolResultForModel.RefusedOutcome, OrchestrationTexts.PageAlready)
            : (ToolResultForModel.DoneOutcome, state.ReadNow ? OrchestrationTexts.PageOffered : OrchestrationTexts.PageJumps);
        return ToolResultForModel.Plain(OpenPageTool.Name, outcome, text);
    }

    private async Task<RoundSlot> CallAsync(OrchestrationRunState state, McpClientRun run, LLMFunctionCall call, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var name = call.FunctionName;
        if (name == OpenPageTool.Name && state.PageReach is not null)
        {
            return new RoundSlot(name, null, ShowPage(state, call));
        }

        if (!state.Toolset.Offers(name))
        {
            state.AddCallLine(CallLineKind.NoSuchTool, string.Empty);
            await actions.AttemptAsync(state, call, ActionNotRunReason.UnknownFunction);
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, OrchestrationTexts.UnknownFunction));
        }

        if (call.IsRejectedUnknownPseudonym)
        {
            state.AddCallLine(CallLineKind.NotAsked, state.Toolset.TargetOf(name).App);
            await actions.AttemptAsync(state, call, ActionNotRunReason.ArgumentsRefused);
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, OrchestrationTexts.UnknownCode));
        }

        if (state.ToolCalls >= Settings.MaxToolCallsPerRun)
        {
            state.AddCallLine(CallLineKind.NotAsked, state.Toolset.TargetOf(name).App);
            await actions.AttemptAsync(state, call, ActionNotRunReason.CallBudgetReached);
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, OrchestrationTexts.ToolBudgetReached));
        }

        if (await RefusalAsync(state, run, call, cancellationToken) is { } refusal)
        {
            state.AddCallLine(refusal, state.Toolset.TargetOf(name).App);
            await actions.AttemptAsync(state, call, refusal == CallLineKind.NeedsAsk
                ? ActionNotRunReason.NeedsOwnerClick
                : ActionNotRunReason.ToolNotInCatalogue);
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome,
                refusal == CallLineKind.NeedsAsk ? OrchestrationTexts.NeedsClick : OrchestrationTexts.ToolGone));
        }

        var arguments = JsonSerializer.SerializeToNode(call.Parameters);
        if (state.Toolset.Searches(name) && SearchQuery.Refusal(arguments) is { } invalid)
        {
            await actions.AttemptAsync(state, call, ActionNotRunReason.ArgumentsRefused);
            return new RoundSlot(name, null, ToolResultForModel.Plain(name, ToolResultForModel.RefusedOutcome, invalid));
        }

        state.ToolCalls++;
        var attempt = await actions.AttemptAsync(state, call);
        McpClientCallResult result;
        try
        {
            result = await run.CallToolAsync(name, arguments, cancellationToken);
        }
        catch (Exception exception)
        {
            actions.Threw(state, attempt, exception);
            throw;
        }

        NoteNames(state, name, result);
        await actions.ReturnedAsync(state, attempt, name, result);
        if (result is { Outcome: McpClientCallOutcome.RequiresConfirmation, Pending: { } pending })
        {
            var plain = ConfirmationPlains.Of(state.Toolset.OfDictor(name), pending.ToolName, pending.Arguments, state.Toolset.Searches(name), state.Toolset.ReadsWarnings(name));
            state.AddPending(PendingConfirmationView.Of(pending) with
            {
                EarlierCallMayHaveRun = state.HadUnknownOutcome(pending.ConnectionName, pending.ToolName),
                Plain = plain,
                AllowedInFrame = plain?.Template == ConfirmationTemplate.VisusSearch && state.Toolset.SearchesOwn(name),
                Sources = state.Sources(),
                Reads = state.Toolset.Reads(name),
            });
            return new RoundSlot(name, pending.Id, null);
        }

        var (app, tool) = state.Toolset.TargetOf(name);
        if (state.Toolset.ReadsWarnings(name))
        {
            state.AddWarningsLine(result.ConnectionName ?? app, result);
            var shown = ForModel(name, result, state.Toolset);
            await actions.GivenAsync(state, attempt, shown);
            return new RoundSlot(name, null, shown);
        }

        if (CallNotices.OfCall(app, tool, result, state.Toolset.Searches(name)) is { } notice)
        {
            state.AddCallNotice(notice);
        }

        var job = await WaitForJobAsync(state, run, name, result, cancellationToken);
        NoteJob(state, name, app, job);
        if (result.Pending is null)
        {
            actions.JobEnded(state, attempt, name, job);
        }

        if (job.Notice == CallNoticeKind.OutcomeUnknown)
        {
            var unknownForModel = ToolResultForModel.OutcomeUnknown(name, app);
            await actions.GivenAsync(state, attempt, unknownForModel);
            return new RoundSlot(name, null, unknownForModel);
        }

        if (job.Notice is null && CallNotices.OfCall(app, tool, result) is null)
        {
            var withheld = AddLine(state, name, job.Result.ConnectionName ?? app, job.Result);
            AddDraftNote(state, name, job.Result, withheld);
            AddReadNote(state, name, job.Result, withheld);
        }

        var forModel = job.Notice == CallNoticeKind.DoneReadInApp
            ? ToolResultForModel.DoneTooLong(name)
            : ForModel(name, job.Result, state.Toolset);
        await actions.GivenAsync(state, attempt, forModel);
        return new RoundSlot(name, null, forModel);
    }

    /// <summary>
    /// After a confirmed <c>create_draft</c> or <c>revise_draft</c> of Dictor: notes the draft, or that Dictor asked back, with the address of its order
    /// (<see cref="DictorDraftAnswer"/>). An Ok answer that still says "working", or a cut "done" one, only says where to look: the
    /// caller comes here only when no job notice is given. The library never allows these two without a click. The other job
    /// tools get the note only when their answer was withheld: the owner then still learns where the finished draft is, or, when the
    /// answer names no order Ratio can read, to look in Dictor.
    /// </summary>
    private static void AddDraftNote(OrchestrationRunState state, string functionName, McpClientCallResult result, bool withheld)
    {
        if (!state.Toolset.WritesDictorDraft(functionName) && !(withheld && state.Toolset.AnswersDictorJob(functionName)))
        {
            return;
        }

        if (result.Outcome == McpClientCallOutcome.Ok
            && DictorJobStatus.Read(result) is DictorJobAnswer.Working or DictorJobAnswer.DoneCut)
        {
            state.AddDraftNote(new DraftNoteView(DraftNoteKind.LookInDictor, null));
            return;
        }

        if (DictorDraftAnswer.Read(result) is not { } draft)
        {
            if (withheld)
            {
                state.AddDraftNote(new DraftNoteView(DraftNoteKind.LookInDictor, null));
            }

            return;
        }

        if (state.Toolset.WritesDictorDraft(functionName))
        {
            state.NoteDraftStep(new DraftStepSeen(
                Guid.Parse(draft.OrderId), state.Toolset.TargetOf(functionName).Tool == DictorJobProtocol.ReviseDraft,
                draft.Kind == DraftNoteKind.Ready, draft.Template));
        }

        if (state.Toolset.DraftTargetOf(functionName) is { } target)
        {
            state.AddDraftNote(new DraftNoteView(draft.Kind, target.WebBase + DictorWeb.OrderPath + draft.OrderId, target));
        }
        else
        {
            // The stored address gives no web address: still say what happened and where.
            state.AddDraftNote(new DraftNoteView(draft.Kind == DraftNoteKind.AskedBack ? draft.Kind : DraftNoteKind.LookInDictor, null));
        }
    }

    /// <summary>After <c>get_note</c> of the owner's Auditus: the way to that note, nothing else of it (<see cref="AuditusNoteAnswer"/>).</summary>
    private static void AddReadNote(OrchestrationRunState state, string functionName, McpClientCallResult result, bool withheld)
    {
        if (!withheld && state.Toolset.NoteTargetOf(functionName) is { } target && AuditusNoteAnswer.NoteId(result) is { } id)
        {
            state.AddReadNote(new ReadNoteView(target.WebBase + AuditusWeb.NotePath + id, target));
        }
    }

    /// <summary>Adds the call's line and says whether the answer was withheld from the model.</summary>
    private static bool AddLine(OrchestrationRunState state, string functionName, string app, McpClientCallResult result)
    {
        var forModel = ToolResultForModel.Of(functionName, result, state.Toolset.OfDictor(functionName), state.Toolset.SearchesOwn(functionName));
        var withheld = forModel[ToolResultForModel.OutcomeKey]?.GetValue<string>() == ToolResultForModel.WithheldOutcome;
        if (state.Toolset.Searches(functionName) && SearchEndOf(result) is { } search)
        {
            state.AddCallLine(search.Line, app, search.Sources);
            return withheld;
        }

        var working = state.Toolset.JobWaitKey(functionName) is not null && DictorJobStatus.WorkingJobId(result) is not null;
        var line = CallLines.Of(
            result.Outcome, state.Toolset.Reads(functionName), withheld, working, ToolResultForModel.IsPartlyWithheld(forModel),
            state.Toolset.ReadsWeather(functionName) && WeatherAnswer.HoldsForecast(result));
        state.AddCallLine(line, app);
        return withheld;
    }

    /// <summary>
    /// How a search ended when Visus answered: what the answer says, else that Ratio looked there or that the answer was an error. Null
    /// when no answer came; the call then gets its ordinary line.
    /// </summary>
    private static SearchEnd? SearchEndOf(McpClientCallResult result) => SearchAnswer.Read(result) ?? result.Outcome switch
    {
        McpClientCallOutcome.Ok => new SearchEnd(CallLineKind.Looked, null),
        McpClientCallOutcome.ToolError => new SearchEnd(CallLineKind.AnswerError, null),
        _ => null,
    };

    /// <summary>What the owner is told about how a job ended; for an unknown end with the job's number.</summary>
    private static void NoteJob(OrchestrationRunState state, string functionName, string app, JobWaitResult job)
    {
        if (job.Notice is { } kind)
        {
            state.AddCallNotice(new CallNoticeView(kind, app, state.Toolset.TargetOf(functionName).Tool, job.JobId));
        }
    }

    /// <summary>
    /// While the result of a Dictor job tool says its job still runs, asks that connection's result tool about it
    /// (<see cref="McpClientRun.PollJobAsync"/>: the library takes the job id from the last result, the question needs no click), after a
    /// short pause, until the job ended or the wait cap is used. A question that times out, finds the app busy or unreachable does not
    /// end the waiting. Done, failed with nothing stored (Dictor's codes) and done-but-cut are told apart; every other end (another error
    /// answer, an answer that says nothing, no answer at the cap, no job to ask about) is unknown and never shown as finished. Waits
    /// count against <see cref="RatioOrchestrationOptions.MaxJobWaitCalls"/> only, never against the tool calls or rounds. When the run
    /// is cancelled or its working time ends while the job of a write still runs, the owner gets the notice that it may have run (see
    /// <see cref="NoteInterruptedWriteJob"/>).
    /// </summary>
    private async Task<JobWaitResult> WaitForJobAsync(
        OrchestrationRunState state, McpClientRun run, string functionName, McpClientCallResult result, CancellationToken cancellationToken)
    {
        if (state.Toolset.JobWaitKey(functionName) is not { } waitKey)
        {
            return new JobWaitResult(result, null);
        }

        if (DictorJobStatus.WorkingJobId(result) is not { } jobId)
        {
            return Ended(state, functionName, result);
        }

        var unanswered = false;
        try
        {
            while (state.JobWaits < Settings.MaxJobWaitCalls)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(Settings.JobWaitPauseMilliseconds), clock, cancellationToken);
                state.JobWaits++;
                var next = await run.PollJobAsync(waitKey, cancellationToken);
                unanswered = next.Outcome is McpClientCallOutcome.Timeout or McpClientCallOutcome.Busy
                    or McpClientCallOutcome.Unreachable or McpClientCallOutcome.ServerError;
                if (unanswered)
                {
                    continue;
                }

                var answer = DictorJobStatus.Read(next);
                if (answer == DictorJobAnswer.Working && DictorJobStatus.WorkingJobId(next) is not null)
                {
                    result = next;
                    continue;
                }

                if (next.Outcome is not (McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError))
                {
                    state.AddCallLine(CallLines.Of(next.Outcome, reads: true, withheld: false, working: false), state.Toolset.TargetOf(functionName).App);
                }

                // Not allowed to ask: the job is still the running one it was.
                if (next.Outcome == McpClientCallOutcome.PollNotAllowed)
                {
                    return new JobWaitResult(result, null);
                }

                if (answer == DictorJobAnswer.Done)
                {
                    return new JobWaitResult(next, null);
                }

                var notice = DictorJobStatus.NoticeOf(answer) ?? CallNoticeKind.OutcomeUnknown;
                return notice == CallNoticeKind.OutcomeUnknown ? new JobWaitResult(result, notice, jobId) : new JobWaitResult(next, notice);
            }

            return unanswered ? new JobWaitResult(result, CallNoticeKind.OutcomeUnknown, jobId) : new JobWaitResult(result, null);
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested)
            {
                NoteInterruptedWriteJob(state, functionName, result);
            }
        }
    }

    /// <summary>A job tool's own answer that already ends its job; a failure that may have stored (Dictor's general one, a revoked token) counts as unknown only for a write.</summary>
    private static JobWaitResult Ended(OrchestrationRunState state, string functionName, McpClientCallResult result)
    {
        var notice = DictorJobStatus.NoticeOf(DictorJobStatus.Read(result));
        var writes = DictorJobProtocol.WriteTools.Contains(state.Toolset.TargetOf(functionName).Tool, StringComparer.Ordinal);
        return new JobWaitResult(result, notice == CallNoticeKind.OutcomeUnknown && !writes ? null : notice);
    }

    /// <summary>
    /// A writing job (<see cref="DictorJobProtocol.WriteTools"/>) that Dictor started and still ran when the run was cancelled or ran
    /// out of time: its result never reaches the model, so the owner gets the notice that it may have been carried out (check in the app).
    /// A wait on a job the model asked for itself (the result tool) gets none: no write of this call started it.
    /// </summary>
    private static void NoteInterruptedWriteJob(OrchestrationRunState state, string functionName, McpClientCallResult lastResult)
    {
        var (app, tool) = state.Toolset.TargetOf(functionName);
        if (DictorJobProtocol.WriteTools.Contains(tool, StringComparer.Ordinal) && DictorJobStatus.WorkingJobId(lastResult) is { } jobId)
        {
            state.AddCallNotice(new CallNoticeView(CallNoticeKind.OutcomeUnknown, lastResult.ConnectionName ?? app, tool, jobId));
        }
    }

    private static string WithCalls(string content, IEnumerable<LLMFunctionCall> calls)
    {
        var listing = string.Join(CallSeparator, calls.Select(call => call.FunctionName + " " + JsonSerializer.Serialize(call.Parameters, Compact)));
        var line = string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.ToolCallsLine, listing);
        return content.Length == 0 ? line : content + Environment.NewLine + line;
    }

    private static int Estimate(LLMProviderRequest request, string? answer)
    {
        var chars = request.SystemPrompt.Length + request.Message.Length + request.ConversationHistory.Sum(message => message.Content.Length)
            + (answer?.Length ?? 0)
            + JsonSerializer.Serialize(request.AvailableFunctions, Compact).Length;
        return chars / HistoryTrim.CharsPerToken;
    }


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
