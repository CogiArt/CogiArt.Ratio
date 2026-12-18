// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Common.Api.Llm.Providers;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The in-memory state of one run (as the library's runs, a restart loses it): the owner, the offered tools, system prompt and notices
/// (set when the run prepared itself in the background), the model conversation (tool results only as filtered by
/// <see cref="ToolResultForModel"/>), the next model input, the conversation shown to the owner, the calls waiting for the owner, the
/// counters of the caps, the status and the run's own cancellation. One regime: only the background work that holds the owner's work
/// gate (<see cref="OrchestrationRunStore.TryEnterAsync"/>) changes the conversation and the counters; every member that a reader or the
/// owner's cancel can reach without the gate (the view, the status, the history snapshot, the last touch) is guarded by a private lock.
/// Answered and Stopped are final: no later transition changes them.
/// </summary>
/// <param name="id">The library's run id</param>
/// <param name="ownerId">The owner who started it</param>
/// <param name="history">The conversation carried over from an earlier run</param>
/// <param name="nowUtc">The start time</param>
public sealed class OrchestrationRunState(Guid id, int ownerId, List<LLMMessage> history, DateTime nowUtc)
{
    private readonly object _sync = new();
    private readonly List<LLMMessage> _history = history;
    private readonly List<RunMessageView> _messages = [];
    private readonly List<PendingConfirmationView> _pending = [];
    private readonly CancellationTokenSource _cancellation = new();
    private IReadOnlyList<ConnectionNotice> _notices = [];
    private List<RoundSlot> _slots = [];
    private DateTime _touchedUtc = nowUtc;
    private OrchestrationRunStatus _status = OrchestrationRunStatus.Working;
    private OrchestrationStopReason _stopReason = OrchestrationStopReason.None;

    public Guid Id { get; } = id;

    public int OwnerId { get; } = ownerId;

    public OrchestrationToolset Toolset { get; private set; } = OrchestrationToolset.Empty;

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
    internal void Prepare(OrchestrationToolset toolset, string systemPrompt, IReadOnlyList<ConnectionNotice> notices)
    {
        Toolset = toolset;
        SystemPrompt = systemPrompt;
        lock (_sync)
        {
            _notices = notices;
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

    internal void AddMessage(RunMessageRole role, string text)
    {
        lock (_sync)
        {
            _messages.Add(new RunMessageView(role, text));
        }
    }

    internal void BeginRound(List<RoundSlot> slots) => _slots = slots;

    internal void AddPending(PendingConfirmationView pending)
    {
        lock (_sync)
        {
            if (_pending.All(waiting => waiting.Id != pending.Id))
            {
                _pending.Add(pending);
            }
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

    /// <summary>Takes the owner's decision on a waiting call: the run works again until the decision is handled. False when it no longer waits for it.</summary>
    internal bool TryBeginDecision(Guid pendingId)
    {
        lock (_sync)
        {
            if (_status != OrchestrationRunStatus.AwaitingConfirmation || _pending.All(waiting => waiting.Id != pendingId))
            {
                return false;
            }

            _status = OrchestrationRunStatus.Working;
            return true;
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
        }

        lock (_sync)
        {
            _pending.RemoveAll(waiting => waiting.Id == pendingId);
        }
    }

    /// <summary>The run waits for the owner; when the owner cancelled meanwhile, it stops instead.</summary>
    internal void Await()
    {
        if (_cancellation.IsCancellationRequested)
        {
            Stop(OrchestrationStopReason.Cancelled);
            return;
        }

        SetStatus(OrchestrationRunStatus.AwaitingConfirmation, OrchestrationStopReason.None);
    }

    internal void Answer(string text)
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return;
            }

            _messages.Add(new RunMessageView(RunMessageRole.Assistant, text));
            _status = OrchestrationRunStatus.Answered;
        }
    }

    internal void Stop(OrchestrationStopReason reason)
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return;
            }

            _pending.Clear();
            _slots = [];
            _status = OrchestrationRunStatus.Stopped;
            _stopReason = reason;
        }
    }

    /// <summary>
    /// The owner's cancel: a run waiting for the owner stops at once (its waiting calls can no longer be confirmed through Regista);
    /// a working run is signalled and stops at its next step (a confirmed write already sent is not aborted). False when it already ended.
    /// </summary>
    internal bool Cancel()
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return false;
            }

            if (_status == OrchestrationRunStatus.AwaitingConfirmation)
            {
                _pending.Clear();
                _slots = [];
                _status = OrchestrationRunStatus.Stopped;
                _stopReason = OrchestrationStopReason.Cancelled;
                return true;
            }
        }

        _cancellation.Cancel();
        return true;
    }

    /// <param name="maxMessages">The most messages carried over, newest kept</param>
    internal List<LLMMessage> HistorySnapshot(int maxMessages)
    {
        lock (_sync)
        {
            return _history.Skip(Math.Max(0, _history.Count - maxMessages))
                .Select(message => new LLMMessage { Role = message.Role, Content = message.Content })
                .ToList();
        }
    }

    /// <param name="after">The cursor: how many messages the reader already has</param>
    public RunView View(int after = 0)
    {
        lock (_sync)
        {
            var from = Math.Clamp(after, 0, _messages.Count);
            return new RunView(Id, _status, _stopReason, _messages.Skip(from).ToList(), _messages.Count, _pending.ToList(), _notices);
        }
    }

    private bool IsFinal => _status is OrchestrationRunStatus.Answered or OrchestrationRunStatus.Stopped;

    private void SetStatus(OrchestrationRunStatus status, OrchestrationStopReason reason)
    {
        lock (_sync)
        {
            if (IsFinal)
            {
                return;
            }

            _status = status;
            _stopReason = reason;
        }
    }
}
