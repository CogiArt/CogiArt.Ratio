// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The in-memory state of one run (as the library's runs, a restart loses it): the owner, the offered tools, system prompt and notices
/// (set when the run prepared itself in the background), the model conversation (tool results only as filtered by
/// <see cref="ToolResultForModel"/>), the next model input, the conversation shown to the owner, the calls waiting for the owner, the
/// notices about writing calls (kept when the run stops), the
/// counters of the caps, the status and the run's own cancellation. One regime: only the background work that holds the owner's work
/// gate (<see cref="OrchestrationRunStore.TryEnterAsync"/>) changes the conversation and the counters; every member that a reader or the
/// owner's cancel can reach without the gate (the view, the status, the history snapshot, the last touch) is guarded by a private lock.
/// Answered and Stopped are final: no later transition changes them.
/// </summary>
/// <param name="id">The library's run id</param>
/// <param name="ownerId">The owner who started it</param>
/// <param name="conversationId">The conversation: the id of its first run</param>
/// <param name="history">The conversation carried over from an earlier run</param>
/// <param name="nowUtc">The start time</param>
public sealed class OrchestrationRunState(Guid id, int ownerId, Guid conversationId, List<LLMMessage> history, DateTime nowUtc)
{
    private readonly object _sync = new();
    private readonly List<LLMMessage> _history = history;
    private readonly List<RunMessageView> _messages = [];
    private readonly List<PendingConfirmationView> _pending = [];
    private readonly List<CallNoticeView> _callNotices = [];
    private readonly List<CallLineView> _calls = [];
    private readonly List<DraftNoteView> _drafts = [];
    private readonly List<ReadNoteView> _readNotes = [];
    private readonly List<DraftStepSeen> _draftSteps = [];
    private CorrectionQuestion? _correction;
    private Dictionary<string, string?>? _names;
    private readonly CancellationTokenSource _cancellation = new();
    private IReadOnlyList<ConnectionNotice> _notices = [];
    private List<RoundSlot> _slots = [];
    private DateTime _touchedUtc = nowUtc;
    private OrchestrationRunStatus _status = OrchestrationRunStatus.Working;
    private OrchestrationStopReason _stopReason = OrchestrationStopReason.None;
    private bool _cancelRequested;
    private bool _dismissed;
    private bool _askedToWrite;
    private bool _foreignContent;
    private bool _readNow;
    private bool _rememberedNow;
    private KcShownPage? _pageWish;
    private readonly List<ForeignSource> _sources = [];
    private bool _pastedText;
    private bool _rememberedPastedText;
    internal const string OwnerTextSeparator = "\n\n";
    private IReadOnlyList<ActiveItemView>? _activeItems;
    private RunMemoryState _memoryState = RunMemoryState.None;
    private IReadOnlyList<MemoryCandidateView> _offered = [];
    private MemoryDose? _dose;
    private IReadOnlyList<MemoryItemView> _stored = [];
    private IReadOnlyList<MemoryContradictionView> _mayContradict = [];
    private bool _capReached;
    private bool _incomplete;
    private bool _commandDiscarded;
    private bool _checkFailed;
    private bool _selectionCapped;
    private bool _pastedKeywordsSkipped;
    private bool _searchSentenceUsed;
    private IReadOnlyList<OwnerFactQuote> _leftToAboutMe = [];
    private int _stampedMessages;

    /// <summary>The content-free record of the run's tool calls.</summary>
    public RunActionRecord Actions { get; } = new();

    /// <summary>The texts of the prompt the record compares values with; dropped with the prompt.</summary>
    internal ActionPromptTexts ActionTexts { get; private set; } = ActionPromptTexts.None;

    /// <summary>When the newest message of the run was stored; a conversation expires from this.</summary>
    public DateTime LastMessageUtc { get; private set; } = nowUtc;

    /// <summary>True when earlier messages of the conversation are missing in this run or in one it continues.</summary>
    public bool HistoryCut { get; init; }

    /// <summary>
    /// True once content that is not the owner's own words entered the conversation (pasted text, a tool call, a remembered item of
    /// pasted origin in the prompt); a continued run keeps it.
    /// </summary>
    public bool ForeignContent
    {
        get
        {
            lock (_sync)
            {
                return _foreignContent;
            }
        }

        internal set
        {
            lock (_sync)
            {
                _foreignContent |= value;
            }
        }
    }

    /// <summary>What the window of this run's message can show; null for a page that says nothing, which gets no way to pages.</summary>
    public PageReach? PageReach { get; init; }

    /// <summary>The apps that window says are there; null when it does not know.</summary>
    public IReadOnlyList<string>? PageRoles { get; init; }

    /// <summary>
    /// True once this run itself read text that can tell the model where to go: pasted text or the result of a call other than the
    /// weather, the official warnings and <see cref="OpenPageTool"/>. An earlier run of the conversation does not count.
    /// </summary>
    internal bool ReadNow
    {
        get
        {
            lock (_sync)
            {
                return _readNow;
            }
        }
    }

    /// <returns>False when this run already names a page</returns>
    internal bool WishPage(KcShownPage page)
    {
        lock (_sync)
        {
            if (_pageWish is not null)
            {
                return false;
            }

            _pageWish = page;
            return true;
        }
    }

    /// <summary>Takes over what an earlier run of the conversation read and pasted.</summary>
    /// <param name="previous">The run this one continues</param>
    internal void CarrySources(OrchestrationRunState previous)
    {
        var carried = previous.Sources();
        lock (_sync)
        {
            _pastedText |= carried?.PastedText == true;
            _rememberedPastedText |= carried?.RememberedPastedText == true;
            foreach (var source in carried?.Connections ?? [])
            {
                Add(source);
            }
        }
    }

    /// <summary>Records that an item remembered from pasted text is in the prompt, which also makes the content foreign.</summary>
    /// <param name="included">True when the prompt holds such an item</param>
    internal void ReadRemembered(bool included)
    {
        lock (_sync)
        {
            _rememberedPastedText |= included;
            _rememberedNow |= included;
            _foreignContent |= included;
        }
    }

    /// <summary>Records the connections whose text the model is given with these results.</summary>
    /// <param name="results">The results of one round as the model gets them</param>
    internal void ReadResults(IEnumerable<JsonObject> results)
    {
        var read = results.Select(ForeignSources.Of).OfType<ForeignSource>().ToList();
        lock (_sync)
        {
            read.ForEach(Add);
        }
    }

    /// <summary>What a card asked for now would name, or null when nothing was read or pasted.</summary>
    internal CardSources? Sources()
    {
        lock (_sync)
        {
            return _sources.Count == 0 && !_pastedText && !_rememberedPastedText
                ? null
                : new CardSources(_sources.ToList(), _pastedText, _rememberedPastedText);
        }
    }

    private void Add(ForeignSource source)
    {
        var index = _sources.FindIndex(known => string.Equals(known.Connection, source.Connection, StringComparison.Ordinal));
        if (index < 0)
        {
            _sources.Add(source);
        }
        else if (!string.Equals(_sources[index].Date, source.Date, StringComparison.Ordinal))
        {
            _sources[index] = source with { Date = null };
        }
    }

    public Guid Id { get; } = id;

    public int OwnerId { get; } = ownerId;

    public Guid ConversationId { get; } = conversationId;

    public DateTime StartedUtc { get; } = nowUtc;

    /// <summary>True once the run asked the owner to confirm a call that writes, also after the decision.</summary>
    public bool AskedToWrite
    {
        get
        {
            lock (_sync)
            {
                return _askedToWrite;
            }
        }
    }

    /// <summary>The order in which the run store took the run (a later run of a conversation has a higher number).</summary>
    public long Sequence { get; internal set; }

    /// <summary>True while the run works or waits for the owner.</summary>
    public bool IsUnfinished
    {
        get
        {
            lock (_sync)
            {
                return !IsFinal;
            }
        }
    }

    /// <summary>True once the owner started a new conversation over this run: it is no longer part of the current conversation.</summary>
    public bool Dismissed
    {
        get
        {
            lock (_sync)
            {
                return _dismissed;
            }
        }

        internal set
        {
            lock (_sync)
            {
                _dismissed = value;
            }
        }
    }

    /// <summary>The segments of the owner's message of this run (empty until the run took it).</summary>
    public IReadOnlyList<MessageSegment> OwnerSegments { get; private set; } = [];

    public RunMemoryState MemoryState
    {
        get
        {
            lock (_sync)
            {
                return _memoryState;
            }
        }
    }

    public OrchestrationToolset Toolset { get; private set; } = OrchestrationToolset.Empty;

    /// <summary>The prompt of every round; empty once the run has ended, as it holds the owner's details.</summary>
    public string SystemPrompt { get; private set; } = string.Empty;

    public string? NextMessage { get; internal set; }

    public OrchestrationRunStatus Status
    {
        get
        {
            lock (_sync)
            {
                return _status;
            }
        }
    }

    public OrchestrationStopReason StopReason
    {
        get
        {
            lock (_sync)
            {
                return _stopReason;
            }
        }
    }

    public int Rounds { get; internal set; }

    public int ToolCalls { get; internal set; }

    public int JobWaits { get; internal set; }

    public long Tokens { get; internal set; }

    public TimeSpan ActiveTime { get; internal set; }

    /// <summary>Cancelled by the owner's cancel or the app's shutdown; the background work of the run observes it.</summary>
    public CancellationToken Cancellation => _cancellation.Token;

    public DateTime TouchedUtc
    {
        get
        {
            lock (_sync)
            {
                return _touchedUtc;
            }
        }

        internal set
        {
            lock (_sync)
            {
                _touchedUtc = value;
            }
        }
    }

    public bool HasUnresolvedSlots => _slots.Any(slot => slot.Result is null);

    public IReadOnlyList<RoundSlot> Slots => _slots;

    /// <param name="toolset">The tools offered to the model</param>
    /// <param name="systemPrompt">The system prompt of every round</param>
    /// <param name="notices">The notices about missing connections or model</param>
    /// <param name="activeItems">The owner's items in the system prompt, or null when the memory was not available</param>
    /// <param name="selectionCapped">More project or decision items matched than fit the run</param>
    /// <param name="searchSentenceUsed">The memory was searched with a search sentence of the model</param>
    /// <param name="pastedKeywordsSkipped">Pasted text named a keyword of an item that was not selected</param>
    /// <param name="actionTexts">The remembered texts and owner details of the prompt</param>
    internal void Prepare(
        OrchestrationToolset toolset, string systemPrompt, IReadOnlyList<ConnectionNotice> notices, IReadOnlyList<ActiveItemView>? activeItems,
        bool selectionCapped = false, bool pastedKeywordsSkipped = false, ActionPromptTexts? actionTexts = null,
        bool searchSentenceUsed = false)
    {
        ActionTexts = actionTexts ?? ActionPromptTexts.None;
        Toolset = toolset;
        SystemPrompt = systemPrompt;
        lock (_sync)
        {
            _notices = notices;
            _activeItems = activeItems;
            _selectionCapped = selectionCapped;
            _pastedKeywordsSkipped = pastedKeywordsSkipped;
            _searchSentenceUsed = searchSentenceUsed;
            if (activeItems is null)
            {
                _memoryState = RunMemoryState.Unavailable;
            }
        }
    }

    internal void AddHistory(string role, string content)
    {
        lock (_sync)
        {
            _history.Add(new LLMMessage { Role = role, Content = content });
        }
    }

    internal List<LLMMessage> HistoryForRequest()
    {
        lock (_sync)
        {
            return _history.ToList();
        }
    }

    /// <summary>The messages of Ratio in this run.</summary>
    internal IReadOnlyList<string> Answers()
    {
        lock (_sync)
        {
            return _messages.Where(message => message.Role == RunMessageRole.Assistant).Select(message => message.Text).ToList();
        }
    }

    internal void AddMessage(RunMessageRole role, string text)
    {
        lock (_sync)
        {
            _messages.Add(new RunMessageView(role, text, []));
        }
    }

    /// <param name="segments">The owner's segments of this run, already checked</param>
    internal void AddOwnerMessage(IReadOnlyList<MessageSegment> segments)
    {
        lock (_sync)
        {
            OwnerSegments = segments.ToList();
            var pasted = OwnerSegments.Any(segment => !segment.IsOwnersRequest);
            _foreignContent |= pasted;
            _readNow |= pasted;
            _pastedText |= pasted;
            _messages.Add(new RunMessageView(RunMessageRole.Owner, string.Join(OwnerTextSeparator, OwnerSegments.Select(segment => segment.Text)), OwnerSegments));
        }
    }

    /// <summary>
    /// Takes the calls of a round. Their results, and those of <see cref="Resolve"/>, are the only way into the model's next message,
    /// so what the model may not see of the official warnings is taken out here. A call of the warnings brings no text of another app
    /// and so does not mark the conversation as foreign.
    /// </summary>
    internal void BeginRound(List<RoundSlot> slots)
    {
        slots.ForEach(Seal);
        _slots = slots;
        var read = slots.Where(slot => slot.FunctionName != OpenPageTool.Name && !Toolset.ReadsWarnings(slot.FunctionName)).ToList();
        ForeignContent = read.Count > 0;
        lock (_sync)
        {
            _readNow |= read.Any(slot => !Toolset.ReadsWeather(slot.FunctionName));
        }
    }

    private void Seal(RoundSlot slot)
    {
        if (slot.Result is { } result && Toolset.ReadsWarnings(slot.FunctionName))
        {
            slot.Result = ToolResultForModel.WithoutWarnings(slot.FunctionName, result);
        }
    }

    internal void AddPending(PendingConfirmationView pending)
    {
        lock (_sync)
        {
            _askedToWrite |= !pending.Reads && pending.Plain?.Template != ConfirmationTemplate.VisusSearch;
            if (_pending.All(waiting => waiting.Id != pending.Id))
            {
                _pending.Add(pending);
            }
        }
    }

    /// <summary>Records a notice about a writing call for the owner; it stays when the run stops.</summary>
    internal void AddCallNotice(CallNoticeView notice)
    {
        lock (_sync)
        {
            _callNotices.Add(notice);
        }
    }

    /// <summary>
    /// Records a line about a call below the messages so far; a line that already stands there is not repeated. A line of the official
    /// warnings replaces an earlier one at the same place; a checked list (found or none) stays until another checked list replaces it, so
    /// a later reading that fails stands beside it.
    /// </summary>
    /// <param name="kind">What happened, or null for no line</param>
    /// <param name="app">The connection (app) name, empty when there is none</param>
    internal void AddCallLine(
        CallLineKind? kind, string app, IReadOnlyList<SearchSource>? sources = null, OfficialWarnings? warnings = null)
    {
        if (kind is not { } known)
        {
            return;
        }

        lock (_sync)
        {
            var line = new CallLineView(known, app, _messages.Count, sources, warnings);
            if (IsWarnings(known))
            {
                _calls.RemoveAll(earlier => IsWarnings(earlier.Kind) && earlier.AfterMessage == line.AfterMessage && earlier.App == app
                    && (IsChecked(known) || !IsChecked(earlier.Kind)));
            }

            if (!_calls.Contains(line))
            {
                _calls.Add(line);
            }
        }
    }

    private static bool IsChecked(CallLineKind kind) => kind is CallLineKind.WarningsFound or CallLineKind.WarningsNone;

    private static bool IsWarnings(CallLineKind kind) => kind is >= CallLineKind.WarningsFound and <= CallLineKind.WarningsNoPlace;

    /// <summary>The line of a reading of the official warnings; a waiting or declined call gets none.</summary>
    /// <param name="app">The connection (app) name</param>
    /// <param name="result">The library's result, or null when an approved call brought none</param>
    internal void AddWarningsLine(string app, McpClientCallResult? result)
    {
        if (result?.Outcome is McpClientCallOutcome.RequiresConfirmation or McpClientCallOutcome.Declined)
        {
            return;
        }

        var end = WarningsAnswer.Read(result);
        AddCallLine(end.Line, app, warnings: end.Warnings);
    }

    /// <summary>Records a note about a draft in Dictor; the same note is not repeated.</summary>
    internal void AddDraftNote(DraftNoteView note)
    {
        lock (_sync)
        {
            if (!_drafts.Contains(note))
            {
                _drafts.Add(note);
            }
        }
    }

    /// <summary>Records a note of Auditus the run read, each once and only the first <see cref="AuditusWeb.NoteLinksPerRun"/>.</summary>
    internal void AddReadNote(ReadNoteView note)
    {
        lock (_sync)
        {
            if (_readNotes.Count < AuditusWeb.NoteLinksPerRun && _readNotes.All(known => known.Url != note.Url))
            {
                _readNotes.Add(note);
            }
        }
    }

    /// <summary>Notes what the run saw of an order; the first of one order stands, unless only a later one brought a draft.</summary>
    internal void NoteDraftStep(DraftStepSeen step)
    {
        lock (_sync)
        {
            var index = _draftSteps.FindIndex(seen => seen.OrderId == step.OrderId);
            if (index < 0)
            {
                _draftSteps.Add(step);
            }
            else if (!_draftSteps[index].Ready && step.Ready)
            {
                _draftSteps[index] = step with { Revision = _draftSteps[index].Revision };
            }
        }
    }

    /// <summary>What the run saw of Dictor's orders; in memory only, and gone after a restart.</summary>
    internal IReadOnlyList<DraftStepSeen> DraftSteps()
    {
        lock (_sync)
        {
            return _draftSteps.ToList();
        }
    }

    /// <summary>Takes the question whether a change of a draft holds from now on, so only one answer gets it; null when there is none.</summary>
    internal CorrectionQuestion? TakeCorrection()
    {
        lock (_sync)
        {
            var question = _correction;
            _correction = null;
            return question;
        }
    }

    /// <summary>Puts the question back after an answer that was refused or failed.</summary>
    internal void ReturnCorrection(CorrectionQuestion question)
    {
        lock (_sync)
        {
            _correction = question;
        }
    }

    /// <summary>True when an earlier call of this tool in the run ended with an unknown outcome (it may have run).</summary>
    /// <param name="app">The connection (app) name</param>
    /// <param name="tool">The tool's name in that app</param>
    internal bool HadUnknownOutcome(string app, string tool)
    {
        lock (_sync)
        {
            return _callNotices.Any(notice => notice.Kind is CallNoticeKind.OutcomeUnknown or CallNoticeKind.SearchUnknown
                && string.Equals(notice.App, app, StringComparison.Ordinal) && string.Equals(notice.Tool, tool, StringComparison.Ordinal));
        }
    }

    /// <summary>True when the run waits for the owner on this call and no other decision of it is in progress.</summary>
    internal bool IsWaitingFor(Guid pendingId)
    {
        lock (_sync)
        {
            return _status == OrchestrationRunStatus.AwaitingConfirmation && _pending.Any(waiting => waiting.Id == pendingId);
        }
    }

    /// <summary>
    /// Takes the owner's decision on a waiting call: the run works again until the decision is handled. Returns the call's card, or null
    /// when the run no longer waits for it.
    /// </summary>
    internal PendingConfirmationView? TryBeginDecision(Guid pendingId)
    {
        lock (_sync)
        {
            var pending = _pending.FirstOrDefault(waiting => waiting.Id == pendingId);
            if (_status != OrchestrationRunStatus.AwaitingConfirmation || pending is null)
            {
                return null;
            }

            _status = OrchestrationRunStatus.Working;
            return pending;
        }
    }

    /// <summary>The name the model called for the waiting call, or null.</summary>
    internal string? FunctionOf(Guid pendingId) => _slots.FirstOrDefault(slot => slot.PendingId == pendingId)?.FunctionName;

    /// <summary>Stores the result of a decided call in every slot that waited for it, then drops its card.</summary>
    /// <param name="pendingId">The decided call</param>
    /// <param name="result">Builds the model's result for a slot from the name the model called</param>
    internal void Resolve(Guid pendingId, Func<string, JsonObject> result)
    {
        foreach (var slot in _slots.Where(slot => slot.PendingId == pendingId && slot.Result is null))
        {
            slot.Result = result(slot.FunctionName);
            Seal(slot);
        }

        lock (_sync)
        {
            _pending.RemoveAll(waiting => waiting.Id == pendingId);
        }
    }

    /// <summary>The run waits for the owner; when the owner cancelled meanwhile, it stops instead.</summary>
    internal void Await()
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return;
            }

            if (_cancelRequested)
            {
                StopLocked(OrchestrationStopReason.Cancelled);
                return;
            }

            _status = OrchestrationRunStatus.AwaitingConfirmation;
            _stopReason = OrchestrationStopReason.None;
        }
    }

    internal void Answer(string text)
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return;
            }

            _messages.Add(new RunMessageView(RunMessageRole.Assistant, text, []));
            _status = OrchestrationRunStatus.Answered;
            SystemPrompt = string.Empty;
            ActionTexts = ActionPromptTexts.None;
            if (_memoryState != RunMemoryState.Unavailable)
            {
                _memoryState = OwnerSegments.Any(segment => segment.IsOwnersRequest)
                    ? RunMemoryState.Pending
                    : RunMemoryState.Done;
            }
        }
    }

    internal void Stop(OrchestrationStopReason reason)
    {
        lock (_sync)
        {
            if (!IsFinal)
            {
                StopLocked(reason);
            }
        }
    }

    /// <summary>
    /// The owner's cancel: a run waiting for the owner stops at once (its waiting calls can no longer be confirmed through Ratio);
    /// a working run is signalled and stops at its next step. A confirmed write in flight is aborted too: before it left Ratio it did
    /// not run (its confirmation is used up), after that its outcome is unknown; either way the run keeps a notice for the owner. False
    /// when it already ended.
    /// </summary>
    internal bool Cancel()
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return false;
            }

            _cancelRequested = true;
            if (_status == OrchestrationRunStatus.AwaitingConfirmation)
            {
                StopLocked(OrchestrationStopReason.Cancelled);
            }
        }

        _cancellation.Cancel();
        return true;
    }

    /// <summary>
    /// A waiting run whose every card ran out stops, with a notice per card that a new confirmation is needed, so an expired card
    /// neither stays on screen nor keeps the owner from sending the next request. A run with a card that can still be confirmed stays.
    /// </summary>
    /// <param name="nowUtc">The current time, the clock the library stamped the cards with</param>
    internal void ExpireOverdue(DateTime nowUtc)
    {
        lock (_sync)
        {
            if (_status != OrchestrationRunStatus.AwaitingConfirmation || _pending.Count == 0 || _pending.Any(card => card.ExpiresUtc > nowUtc))
            {
                return;
            }

            _callNotices.AddRange(_pending.Select(card => new CallNoticeView(CallNoticeKind.NewConfirmationNeeded, card.ConnectionName, card.ToolName)));
            StopLocked(OrchestrationStopReason.RunExpired);
        }
    }

    /// <param name="result">What the memory pass came to</param>
    /// <param name="correction">The question about a change of a draft, or null</param>
    internal void FinishMemory(MemoryPassResult result, CorrectionQuestion? correction)
    {
        lock (_sync)
        {
            if (_memoryState != RunMemoryState.Pending)
            {
                return;
            }

            _memoryState = result.State;
            _offered = result.Offered;
            _dose = result.Dose;
            _stored = result.Stored;
            _mayContradict = result.MayContradict;
            _capReached = result.CapReached;
            _incomplete = result.Incomplete;
            _commandDiscarded = result.CommandDiscarded;
            _checkFailed = result.CheckFailed;
            _leftToAboutMe = result.LeftToAboutMe ?? [];
            _correction = correction;
        }
    }

    /// <summary>The owner's sentences the memory pass left to «About me» instead of asking; in memory only, like the cards.</summary>
    internal IReadOnlyList<OwnerFactQuote> LeftToAboutMe()
    {
        lock (_sync)
        {
            return _leftToAboutMe;
        }
    }

    /// <param name="checkFailed">True when the pass came to no result at all</param>
    internal void MemoryNotNoted(bool checkFailed)
    {
        lock (_sync)
        {
            if (_memoryState == RunMemoryState.Pending)
            {
                _memoryState = RunMemoryState.NotNoted;
                _checkFailed = checkFailed;
            }
        }
    }

    /// <summary>
    /// The fixed instruction that stands before this run's model message, with its separator, or null. It is for this run alone: the
    /// copy of the history for a later run is without it, as a history rebuilt after a restart is.
    /// </summary>
    internal string? OpeningInstruction { get; init; }

    /// <summary>A copy of the model history, for a run that continues this one.</summary>
    internal List<LLMMessage> HistorySnapshot()
    {
        lock (_sync)
        {
            return _history
                .Select(message => new LLMMessage { Role = message.Role, Content = WithoutOpening(message.Content) })
                .ToList();
        }
    }

    private string WithoutOpening(string content) =>
        OpeningInstruction is { } opening && content.StartsWith(opening, StringComparison.Ordinal) ? content[opening.Length..] : content;

    /// <summary>Takes the names another app gave beside an answer this run got; an empty list still marks the run as one with names.</summary>
    /// <param name="given">The entries as given</param>
    internal void AddNames(IReadOnlyDictionary<string, string> given)
    {
        var clean = ReadableNames.Clean(given);
        lock (_sync)
        {
            _names ??= new Dictionary<string, string?>(StringComparer.Ordinal);
            ReadableNames.Add(_names, clean);
        }
    }

    /// <summary>The names of this run, null for unknown; null when it was given none.</summary>
    internal Dictionary<string, string?>? Names()
    {
        lock (_sync)
        {
            return _names is null ? null : new Dictionary<string, string?>(_names, StringComparer.Ordinal);
        }
    }

    /// <summary>The run as it is stored now; a new message moves <see cref="LastMessageUtc"/>.</summary>
    internal RunRecord Record(DateTime now)
    {
        var sources = Sources();
        lock (_sync)
        {
            if (_messages.Count != _stampedMessages)
            {
                _stampedMessages = _messages.Count;
                LastMessageUtc = now;
            }

            return new RunRecord(_status, _stopReason, StartedUtc, _foreignContent, HistoryCut, _askedToWrite, _messages.ToList(), OwnerSegments,
                sources, _callNotices.ToList(), _calls.ToList(), _drafts.ToList(),
                _names is null ? null : new Dictionary<string, string?>(_names, StringComparer.Ordinal),
                _readNotes.Count == 0 ? null : _readNotes.ToList());
        }
    }

    /// <summary>
    /// A stored run as it comes back after a restart. One that worked or waited is stopped as interrupted: no card and no consent
    /// survives. <paramref name="history"/> holds the earlier messages of the conversation and gets this run's.
    /// </summary>
    internal static OrchestrationRunState Restore(
        Guid id, int ownerId, Guid conversationId, long sequence, DateTime lastMessageUtc, bool closed, RunRecord record, List<RunHistoryEntry> history,
        bool earlierCut = false)
    {
        var answers = record.Messages.Where(message => message.Role == RunMessageRole.Assistant).Select(message => message.Text).ToList();
        if (answers.Count > 0 && record.OwnerSegments.Count > 0)
        {
            history.Add(new RunHistoryEntry(HistoryRoles.User, PastedTextWrapper.ForModel(record.OwnerSegments)));
            history.Add(new RunHistoryEntry(HistoryRoles.Assistant, string.Join(OwnerTextSeparator, answers)));
        }

        var state = new OrchestrationRunState(
            id, ownerId, conversationId, history.Select(entry => new LLMMessage { Role = entry.Role, Content = entry.Content }).ToList(), record.StartedUtc)
        {
            HistoryCut = earlierCut || record.HistoryCut || HadToolCalls(record),
        };
        var finished = record.Status is OrchestrationRunStatus.Answered or OrchestrationRunStatus.Stopped;
        state.Sequence = sequence;
        state.LastMessageUtc = lastMessageUtc;
        state.TouchedUtc = lastMessageUtc;
        state.OwnerSegments = record.OwnerSegments;
        state._messages.AddRange(record.Messages);
        state._stampedMessages = record.Messages.Count;
        state._callNotices.AddRange(record.CallNotices);
        state._calls.AddRange(record.Calls);
        state._drafts.AddRange(record.Drafts);
        state._readNotes.AddRange(record.ReadNotes ?? []);
        state._names = record.Names is null ? null : new Dictionary<string, string?>(record.Names, StringComparer.Ordinal);
        state._askedToWrite = record.AskedToWrite;
        state._foreignContent = record.ForeignContent ?? true;
        state._pastedText = record.Sources?.PastedText == true;
        state._rememberedPastedText = record.Sources?.RememberedPastedText == true;
        state._sources.AddRange(record.Sources?.Connections ?? []);
        state._dismissed = closed;
        state._status = finished ? record.Status : OrchestrationRunStatus.Stopped;
        state._stopReason = finished ? record.StopReason : OrchestrationStopReason.Interrupted;
        state._memoryState = state._status == OrchestrationRunStatus.Answered ? RunMemoryState.Done : RunMemoryState.NotNoted;
        return state;
    }

    /// <summary>
    /// Whether what is stored of a run shows a tool call, whose results are never stored: a line or notice about a call, a note about a
    /// draft, a write that was asked for, or a connection that was read. A call that left none of these cannot be told.
    /// </summary>
    private static bool HadToolCalls(RunRecord record) =>
        record.Calls.Count > 0 || record.CallNotices.Count > 0 || record.Drafts.Count > 0 || record.ReadNotes is { Count: > 0 } || record.AskedToWrite
        || record.Sources?.Connections is { Count: > 0 };

    /// <param name="after">The cursor: how many messages the reader already has</param>
    public RunView View(int after = 0)
    {
        lock (_sync)
        {
            var from = Math.Clamp(after, 0, _messages.Count);
            var memory = new RunMemoryView(_memoryState, _activeItems ?? [], _offered, _stored, _capReached, _mayContradict, _incomplete, _commandDiscarded, _selectionCapped, _pastedKeywordsSkipped, _dose, SearchSentenceUsed: _searchSentenceUsed, Correction: _correction, CheckFailed: _checkFailed);
            return new RunView(
                Id, _status, _stopReason, _messages.Skip(from).ToList(), _messages.Count, _pending.ToList(), _notices, _callNotices.ToList(), memory, Sequence, _calls.ToList(), _foreignContent, _drafts.ToList(), ConversationId)
            {
                ReadNotes = _readNotes.ToList(),
                PageWish = _pageWish is { } wish ? // Text read in this message, or remembered from pasted text and in its prompt, only offers a button. Older foreign
                // content of the conversation does not: else every read mail would end the jumps for good, and the most such
                // content can do is change the page inside the owner's own apps.
                new PageWishView(wish.Role, wish.Name, !_readNow && !_rememberedNow) : null,
            };
        }
    }

    private void StopLocked(OrchestrationStopReason reason)
    {
        _pending.Clear();
        _slots = [];
        _status = OrchestrationRunStatus.Stopped;
        _stopReason = reason;
        SystemPrompt = string.Empty;
        ActionTexts = ActionPromptTexts.None;
        Actions.SettleWaiting(reason == OrchestrationStopReason.RunExpired);
        if (_memoryState == RunMemoryState.None)
        {
            _memoryState = RunMemoryState.NotNoted;
        }
    }

    private bool IsFinal => _status is OrchestrationRunStatus.Answered or OrchestrationRunStatus.Stopped;
}
