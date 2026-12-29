// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Application.Memory;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Ratio's orchestration, request side (scoped): starts a run, reads it from a message cursor, cancels it, starts the owner's decision
/// on a waiting call and hands the decision's outcome on. The work itself is <see cref="OrchestrationRunLoop"/>, run in the background by
/// <see cref="OrchestrationRunner"/> in a scope of its own, so the HTTP request no longer bounds a run: its own caps do. It never
/// confirms a waiting call itself: the owner's confirmation route does that and hands the library's result to
/// <see cref="ContinueDecisionAsync"/>.
/// </summary>
/// <param name="mcp">The library's McpClient area of the current owner (begins and finds the library's runs)</param>
/// <param name="owner">The current owner</param>
/// <param name="store">The runs in memory</param>
/// <param name="runner">Works runs in the background</param>
/// <param name="memory">The memory store: a read of a run brings its memory part up to date</param>
/// <param name="connections">The library's connection list: a link to a draft is checked against it at every view</param>
/// <param name="aboutMe">The details of the house</param>
/// <param name="aboutMeModel">Reads what the code cannot for «About me», on the owner's click alone</param>
/// <param name="options">The caps</param>
/// <param name="clock">The time source</param>
/// <param name="record">The stored record of actions</param>
/// <param name="actions">Collects the record of a run</param>
/// <param name="logger">Ids only</param>
public sealed class OrchestrationService(
    IKcMcpClientService mcp, ICurrentOwnerId owner, OrchestrationRunStore store, OrchestrationRunner runner, IMemoryStore memory,
    McpClientConnectionService connections, IConversationArchive archive, IAboutMeReader aboutMe, AboutMeModelReader aboutMeModel, IOptions<RatioOrchestrationOptions> options, TimeProvider clock,
    IActionRecordArchive record, ActionRecorder actions, ILogger<OrchestrationService> logger)
{
    private RatioOrchestrationOptions Settings => options.Value;

    /// <summary>
    /// Takes the owner's request and starts its run in the background; answers at once with the run's view (status Working). Segments
    /// without text are dropped; the message needs one segment with text and at most <see cref="RatioOrchestrationOptions.MaxMessageChars"/>
    /// characters in all segments together. The first run's id is the conversation id; a continued run keeps the conversation of the
    /// run it continues. A closed run cannot be continued (answered like an unknown one). Refused while a run of the owner waits for a confirmation card; checked under the owner's work gate, which every
    /// change to waiting happens under. The model gets speech and unclassified text as they are and every pasted segment wrapped (<see cref="PastedTextWrapper"/>),
    /// so a request in the old shape (one unclassified segment, already trimmed) reaches the model exactly as before.
    /// </summary>
    /// <param name="segments">The owner's segments in order</param>
    /// <param name="continueRunId">An earlier run whose conversation the model gets as history, or null</param>
    public async Task<OrchestrationStart> StartAsync(IReadOnlyList<MessageSegment> segments, Guid? continueRunId)
    {
        var kept = segments.Where(segment => !string.IsNullOrWhiteSpace(segment.Text)).ToList();
        if (kept.Count == 0 || kept.Sum(segment => segment.Text.Length) > Settings.MaxMessageChars)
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
            await record.SaveChangedAsync();
            if (store.WaitingRunId(owner.Value) is { } waiting)
            {
                return new OrchestrationStart(null, OrchestrationRefusal.ConfirmationWaiting, waiting);
            }

            var carried = new CarriedHistory([], false);
            OrchestrationRunState? previous = null;
            if (continueRunId is { } previousId)
            {
                previous = store.Find(previousId, owner.Value);
                if (previous is null || previous.Dismissed)
                {
                    return new OrchestrationStart(null, OrchestrationRefusal.NotFound);
                }

                carried = HistoryTrim.Carry(
                    previous.HistorySnapshot(), Settings.MaxHistoryMessages, HistoryTrim.Cap(Settings.MaxRunTokens));
            }

            // Foreign at the start: a continued conversation that was marked, or anything the owner did not type or speak.
            var foreign = previous?.ForeignContent == true || kept.Any(segment => segment.Kind != MessageSegmentKind.Speech);
            var runId = mcp.BeginRun(foreign).Id;
            var state = new OrchestrationRunState(runId, owner.Value, previous?.ConversationId ?? runId, carried.Messages, Now())
            {
                HistoryCut = previous?.HistoryCut == true || carried.Cut,
            };
            state.ForeignContent = foreign;
            if (previous is not null)
            {
                state.CarrySources(previous);
            }

            state.AddOwnerMessage(kept);
            state.NextMessage = PastedTextWrapper.ForModel(kept);
            store.Add(state);
            await archive.SaveAsync(state);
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

    /// <summary>
    /// The owner's run from the cursor on, or null. The memory part is brought up to date against the store (<see cref="RunMemoryCurrent"/>)
    /// by one read of the ids it names and of the numbers of its line or collecting card (a read that writes nothing; while the pass has not finished, state None or Pending, the store is not touched at all); when that read fails, the part says the memory is not available and keeps the notices of the pass (<see cref="RunMemoryCurrent.Unavailable"/>).
    /// </summary>
    /// <param name="runId">The run</param>
    /// <param name="after">How many messages the reader already has</param>
    /// <param name="withMemory">False for a session that must not see the memory: the part is left out and the store is not read</param>
    /// <param name="cancellationToken">Cancels the store read</param>
    public async Task<RunView?> FindAsync(Guid runId, int after, bool withMemory, CancellationToken cancellationToken)
    {
        if (store.Find(runId, owner.Value) is not { } state)
        {
            return null;
        }

        var view = state.View(after);
        if (view.Status == OrchestrationRunStatus.Stopped)
        {
            await record.SaveAsync(state);
        }

        return await ViewAsync(view, withMemory, cancellationToken);
    }

    /// <summary>The run ids of the owner's current conversation (see <see cref="OrchestrationRunStore.CurrentRunIds"/>).</summary>
    public IReadOnlyList<Guid> CurrentRunIds() => store.CurrentRunIds(owner.Value);

    /// <summary>The owner's conversations that are still in memory, closed ones included (<see cref="ConversationOverviews"/>).</summary>
    /// <param name="currentOnly">True for a session that may only see the current conversation</param>
    public IReadOnlyList<ConversationOverview> Conversations(bool currentOnly) =>
        ConversationOverviews.Of(store.AllConversations(owner.Value), store.CurrentRunIds(owner.Value), currentOnly);

    /// <summary>What the conversation suggests for «About me», read from the owner's own words, by code and, for what the code found
    /// nothing for, by one model call: only on the owner's click. Null when the owner holds no such conversation (any more).</summary>
    /// <param name="conversationId">The conversation</param>
    /// <param name="cancellationToken">The request's end</param>
    public async Task<AboutMePrefill?> AboutMePrefillAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var runs = store.Conversation(owner.Value, conversationId);
        if (runs.Count == 0)
        {
            return null;
        }

        var messages = Messages(runs);
        var facts = await OwnerFactsAsync(runs, conversationId, cancellationToken);
        var prefill = AboutMePrefillReader.Read(messages, facts);
        if (!prefill.IsComplete)
        {
            prefill = AboutMePrefillReader.Read(messages, facts, await aboutMeModel.ReadAsync(messages, cancellationToken));
        }

        return await FittingAsync(prefill, cancellationToken);
    }

    private static List<RunMessageView> Messages(IReadOnlyList<OrchestrationRunState> runs) => runs.SelectMany(run => run.View().Messages).ToList();

    private async Task<AboutMePrefill> FittingAsync(AboutMePrefill prefill, CancellationToken cancellationToken) =>
        prefill.PostalCode is null ? prefill : AboutMeOffer.Fitting(prefill, await aboutMe.ReadAsync(fresh: false, cancellationToken));

    /// <summary>The sentences of the conversation the memory pass assigned to a field: waiting, kept, or left to «About me».</summary>
    private async Task<List<OwnerFactQuote>> OwnerFactsAsync(
        IReadOnlyList<OrchestrationRunState> runs, Guid conversationId, CancellationToken cancellationToken)
    {
        var waiting = await memory.WaitingCandidatesAsync(owner.Value, cancellationToken);
        var active = await memory.ActiveItemsAsync(owner.Value, cancellationToken);
        var own = await memory.ConversationCandidateIdsAsync(owner.Value, conversationId, cancellationToken);
        return waiting.Where(candidate => candidate.ConversationId == conversationId && candidate.AboutField is not null)
            .Select(candidate => new OwnerFactQuote(candidate.AboutField!.Value, candidate.OriginQuote))
            .Concat(active.Where(item => item.IsOwnerFact && item.AboutField is not null && item.CandidateId is { } id && own.Contains(id))
                .Select(item => new OwnerFactQuote(item.AboutField!.Value, item.OriginQuote)))
            .Concat(runs.SelectMany(run => run.LeftToAboutMe()))
            .ToList();
    }

    /// <summary>
    /// The owner started a new conversation: closes the conversations of the named runs up to those runs, so the current conversation no
    /// longer brings them back. A named waiting run is cancelled (nothing runs). Of the earlier runs the owner did not name, only the
    /// finished ones are closed: an unfinished one was never seen and stays reachable. Newer runs are untouched. Holds the owner's work gate, so it is refused as busy while any run of the owner works.
    /// </summary>
    /// <param name="runIds">The runs the owner saw</param>
    public async Task<OrchestrationRefusal> CloseConversationAsync(IReadOnlyList<Guid> runIds)
    {
        using var lease = await store.TryEnterAsync(owner.Value);
        if (lease is null)
        {
            return OrchestrationRefusal.Busy;
        }

        var named = runIds.Select(runId => store.Find(runId, owner.Value)).OfType<OrchestrationRunState>().ToList();
        if (named.Count == 0)
        {
            return OrchestrationRefusal.NotFound;
        }

        var seen = named.ToHashSet();
        foreach (var state in named.SelectMany(store.ConversationThrough).Distinct().Where(run => seen.Contains(run) || !run.IsUnfinished))
        {
            if (state.Cancel())
            {
                logger.LogInformation("Orchestration run {RunId}: cancelled by the owner's new conversation", state.Id);
            }

            state.Dismissed = true;
            await archive.SaveAsync(state);
        }

        return OrchestrationRefusal.None;
    }

    /// <summary>The owner's cancel of a run: see <see cref="OrchestrationRunState.Cancel"/>. Null when the run is unknown to this owner.</summary>
    /// <param name="runId">The run</param>
    /// <param name="cancellationToken">Cancels the store read of the memory part</param>
    public async Task<RunView?> CancelAsync(Guid runId, CancellationToken cancellationToken)
    {
        if (store.Find(runId, owner.Value) is not { } state)
        {
            return null;
        }

        if (state.Cancel())
        {
            logger.LogInformation("Orchestration run {RunId}: cancel requested by the owner", state.Id);
        }

        await archive.SaveAsync(state);
        return await ViewAsync(state.View(), true, cancellationToken);
    }

    /// <summary>
    /// Deletes a conversation of the owner for good, stored and held; a waiting call of it is cancelled first. Refused as busy while
    /// any run of the owner works.
    /// </summary>
    public async Task<OrchestrationRefusal> DeleteConversationAsync(Guid conversationId)
    {
        using var lease = await store.TryEnterAsync(owner.Value);
        if (lease is null)
        {
            return OrchestrationRefusal.Busy;
        }

        var runs = store.Conversation(owner.Value, conversationId);
        if (runs.Count == 0)
        {
            return OrchestrationRefusal.NotFound;
        }

        foreach (var run in runs)
        {
            run.Cancel();
        }

        await archive.DeleteAsync(owner.Value, conversationId);
        return OrchestrationRefusal.None;
    }

    /// <summary>
    /// Starts the owner's decision on a waiting call of a run: refused when the run or the call is unknown to this owner or already being
    /// decided, or while another run of the owner works. The caller (the owner's confirmation route only) confirms or declines on
    /// <see cref="OrchestrationDecisionLease.Run"/> and then hands the outcome to <see cref="ContinueDecisionAsync"/> or ends the run
    /// (<see cref="EndDecisionAsync"/>).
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

    /// <summary>Records what the owner decided on a waiting call, before the library is asked to run or drop it.</summary>
    /// <param name="lease">The decision started by <see cref="BeginDecisionAsync"/></param>
    /// <param name="approved">True when the owner approved</param>
    public Task NoteOwnerActAsync(OrchestrationDecisionLease lease, bool approved) =>
        actions.OwnerActedAsync(lease.State, lease.PendingId, approved);

    /// <summary>How many calls the record of actions holds and how long one stays.</summary>
    public async Task<ActionRecordSummary> ActionRecordAsync(CancellationToken cancellationToken) =>
        new(await record.CountAsync(owner.Value, cancellationToken), ActionRecordLimits.RetentionDays);

    /// <summary>Deletes the owner's record of actions. Refused as busy while any run of the owner works.</summary>
    public async Task<OrchestrationRefusal> DeleteActionRecordAsync()
    {
        using var lease = await store.TryEnterAsync(owner.Value);
        if (lease is null)
        {
            return OrchestrationRefusal.Busy;
        }

        await record.DeleteAllAsync(owner.Value);
        return OrchestrationRefusal.None;
    }

    /// <summary>
    /// Continues the run in the background after the owner's decision: first records the owner's notice about the call (unknown outcome,
    /// not run with its confirmation used up, or refused; see <see cref="CallNotices.OfDecision"/>), so it is in the view this route
    /// answers with and stays even when a cancel stops the run; then the background work waits for a Dictor job the confirmed call
    /// started, records the result for the model and, once every waiting call of the round is decided, works the next rounds. Answers
    /// at once with the run's view, brought up to date against the memory store like every other read (<see cref="FindAsync"/>).
    /// </summary>
    /// <param name="lease">The decision started by <see cref="BeginDecisionAsync"/>; its gate passes to the background work</param>
    /// <param name="decision">The owner's decision and what it came to</param>
    /// <param name="cancellationToken">Cancels the store read of the memory part (the background work is not affected)</param>
    public async Task<RunView> ContinueDecisionAsync(OrchestrationDecisionLease lease, OwnerDecisionOutcome decision, CancellationToken cancellationToken)
    {
        var state = lease.State;
        var pending = lease.Pending;
        if (CallNotices.OfDecision(pending, decision) is { } notice)
        {
            state.AddCallNotice(notice);
        }

        actions.Decided(state, pending.Id, decision);
        await actions.StoreAsync(state);
        runner.Launch(state, lease.HandOver(), (loop, cancellation) => loop.DecidedAsync(state, pending, decision, cancellation));
        return await ViewAsync(state.View(), true, cancellationToken);
    }

    /// <summary>
    /// Ends the run after a decline in a session opened with a recovery code: it stops at once with every card it still had, nothing
    /// goes to the background, so neither the model nor a tool is called again. Answers with the run's view without the memory part,
    /// which such a session must not see.
    /// </summary>
    /// <param name="lease">The decision started by <see cref="BeginDecisionAsync"/>; the caller disposes it, which frees the gate</param>
    /// <param name="cancellationToken">Cancels the read of the connections for the view (the run has ended already)</param>
    public async Task<RunView> EndDecisionAsync(OrchestrationDecisionLease lease, CancellationToken cancellationToken)
    {
        lease.State.Stop(OrchestrationStopReason.Cancelled);
        await archive.SaveAsync(lease.State);
        logger.LogInformation("Orchestration run {RunId}: ended by a decline in a restricted session", lease.State.Id);
        return await ViewAsync(lease.State.View(), false, cancellationToken);
    }

    private async Task<RunView> ViewAsync(RunView view, bool withMemory, CancellationToken cancellationToken)
    {
        var linked = await WithCurrentDraftsAsync(view, cancellationToken);
        return withMemory ? await CurrentAsync(await WithConversationAsync(linked, cancellationToken), cancellationToken) : linked.WithoutMemory();
    }

    /// <summary>What only the whole conversation tells: the names, since a later answer may name a placeholder of an earlier one, and
    /// whether the card for «About me» is offered (a yes or no alone, the values are read on the owner's click).</summary>
    private async Task<RunView> WithConversationAsync(RunView view, CancellationToken cancellationToken)
    {
        if (store.Find(view.Id, owner.Value) is not { } state)
        {
            return view;
        }

        var runs = store.Conversation(owner.Value, state.ConversationId);
        // Only the newest run answers yes, so there is one card.
        var offered = runs[^1].View().Id == view.Id && view.Status is not (OrchestrationRunStatus.Working or OrchestrationRunStatus.AwaitingConfirmation)
            && await OffersAboutMeAsync(runs, state.ConversationId, view, cancellationToken);
        return view with { Names = ConversationNames.Of(runs), AboutMeOffered = offered };
    }

    // At the end of the getting to know: not while Ratio's last message still asks one of the fixed questions.
    // Once the memory pass has finished, its sentences count too, as they do for what the card opens with. A sentence it left to
    // «About me» offers the card also when the code reads no value in it: the model reads it on the click.
    private async Task<bool> OffersAboutMeAsync(
        IReadOnlyList<OrchestrationRunState> runs, Guid conversationId, RunView view, CancellationToken cancellationToken)
    {
        var messages = Messages(runs);
        var last = messages.LastOrDefault(message => message.Role == RunMessageRole.Assistant);
        if (last is null || OnboardingQuestions.StillAsks(last.Text))
        {
            return false;
        }

        try
        {
            var facts = view.Memory.State == RunMemoryState.Pending ? [] : await OwnerFactsAsync(runs, conversationId, cancellationToken);
            var prefill = AboutMePrefillReader.Read(messages, facts);
            var left = runs.SelectMany(run => run.LeftToAboutMe()).ToList();
            if (prefill == AboutMePrefill.Empty && left.Count == 0)
            {
                return false;
            }

            var details = await aboutMe.ReadAsync(fresh: false, cancellationToken);
            return AboutMeOffer.Adds(prefill, details) || (!details.Unreachable && left.Any(fact => !AboutOwnerFields.AtHouse(details, fact.Field)));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Orchestration run {RunId}: the offer for «About me» could not be decided ({ExceptionType})", view.Id, exception.GetType().Name);
            return false;
        }
    }

    private async Task<RunView> WithCurrentDraftsAsync(RunView view, CancellationToken cancellationToken)
    {
        if (view.Drafts.All(note => note.Target is null))
        {
            return view;
        }

        try
        {
            return view with { Drafts = DraftNotes.Current(view.Drafts, await connections.ListAsync(cancellationToken)) };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Orchestration run {RunId}: the connections could not be read ({ExceptionType})", view.Id, exception.GetType().Name);
            return view with { Drafts = DraftNotes.Current(view.Drafts, []) };
        }
    }

    private async Task<RunView> CurrentAsync(RunView view, CancellationToken cancellationToken)
    {
        if (view.Memory.State is RunMemoryState.None or RunMemoryState.Pending)
        {
            return view;
        }

        var (candidateIds, itemIds) = RunMemoryCurrent.Names(view.Memory);
        Guid? doseConversationId = view.Memory.Dose is null ? null : view.ConversationId;
        if (candidateIds.Count == 0 && itemIds.Count == 0 && doseConversationId is null)
        {
            return view;
        }

        try
        {
            var current = await memory.CurrentAsync(owner.Value, candidateIds, itemIds, doseConversationId, cancellationToken);
            return view with { Memory = RunMemoryCurrent.Apply(view.Memory, current) };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Orchestration run {RunId}: the memory part could not be brought up to date", view.Id);
            return view with { Memory = RunMemoryCurrent.Unavailable(view.Memory) };
        }
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
