// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Common.Api.Llm.Providers;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The in-memory state of one run (as the library's runs, a restart loses it): the owner, the offered tools and system prompt fixed at
/// the start, the model conversation (tool results only as filtered by <see cref="ToolResultForModel"/>), the next model input, the
/// conversation shown to the owner, the calls waiting for the owner, the counters of the caps and the status. One regime: only the holder
/// of the owner's work gate (<see cref="OrchestrationRunStore.TryEnter"/>) changes it; every member that a reader without the gate can
/// reach (the view, the history snapshot, the last touch) is guarded by a private lock.
/// </summary>
/// <param name="id">The library's run id</param>
/// <param name="ownerId">The owner who started it</param>
/// <param name="toolset">The tools offered to the model</param>
/// <param name="systemPrompt">The system prompt of every round</param>
/// <param name="notices">The notices about missing connections or model</param>
/// <param name="history">The conversation carried over from an earlier run</param>
/// <param name="nowUtc">The start time</param>
public sealed class OrchestrationRunState(
    Guid id, int ownerId, OrchestrationToolset toolset, string systemPrompt, IReadOnlyList<ConnectionNotice> notices, List<LLMMessage> history,
    DateTime nowUtc)
{
    private readonly object _sync = new();
    private readonly List<LLMMessage> _history = history;
    private readonly List<RunMessageView> _messages = [];
    private readonly List<PendingConfirmationView> _pending = [];
    private List<RoundSlot> _slots = [];
    private DateTime _touchedUtc = nowUtc;

    public Guid Id { get; } = id;

    public int OwnerId { get; } = ownerId;

    public OrchestrationToolset Toolset { get; } = toolset;

    public string SystemPrompt { get; } = systemPrompt;

    public IReadOnlyList<ConnectionNotice> Notices { get; } = notices;

    public string? NextMessage { get; internal set; }

    public OrchestrationRunStatus Status { get; private set; } = OrchestrationRunStatus.Working;

    public OrchestrationStopReason StopReason { get; private set; } = OrchestrationStopReason.None;

    public int Rounds { get; internal set; }

    public int ToolCalls { get; internal set; }

    public long Tokens { get; internal set; }

    public TimeSpan ActiveTime { get; internal set; }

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

    internal bool IsWaitingFor(Guid pendingId)
    {
        lock (_sync)
        {
            return Status == OrchestrationRunStatus.AwaitingConfirmation && _pending.Any(waiting => waiting.Id == pendingId);
        }
    }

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

    internal void Await() => SetStatus(OrchestrationRunStatus.AwaitingConfirmation, OrchestrationStopReason.None);

    internal void Resume() => SetStatus(OrchestrationRunStatus.Working, OrchestrationStopReason.None);

    internal void Answer(string text)
    {
        AddMessage(RunMessageRole.Assistant, text);
        SetStatus(OrchestrationRunStatus.Answered, OrchestrationStopReason.None);
    }

    internal void Stop(OrchestrationStopReason reason)
    {
        lock (_sync)
        {
            _pending.Clear();
        }

        _slots = [];
        SetStatus(OrchestrationRunStatus.Stopped, reason);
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

    public RunView View()
    {
        lock (_sync)
        {
            return new RunView(Id, Status, StopReason, _messages.ToList(), _pending.ToList(), Notices);
        }
    }

    private void SetStatus(OrchestrationRunStatus status, OrchestrationStopReason reason)
    {
        lock (_sync)
        {
            Status = status;
            StopReason = reason;
        }
    }
}
