// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Core;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The runs (singleton), each visible only to the owner who started it, held in memory and stored by <see cref="IConversationArchive"/>, and dropped with their conversation
/// <see cref="KcConversationRetention.Days"/> days after its last message unless it works or waits (a waiting run whose cards all ran out is stopped on the next access); and one work gate per owner, so only one run works at a time. A run's background
/// work releases the gate right after it published its status, so entering waits up to <see cref="GateGraceMilliseconds"/> before it
/// answers busy (a client that saw the status never gets a stale busy). The order numbers start at the process start time in
/// milliseconds, so a page that outlives a restart still sorts new runs after the old ones it shows.
/// </summary>
/// <param name="clock">The time source</param>
public sealed class OrchestrationRunStore(TimeProvider clock)
{
    public const int GateGraceMilliseconds = 1_000;
    public const int MaxCurrentRuns = 20;

    private readonly ConcurrentDictionary<Guid, OrchestrationRunState> _runs = new();
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _gates = new();
    private long _sequence = clock.GetUtcNow().ToUnixTimeMilliseconds();

    public void Add(OrchestrationRunState state)
    {
        Prune();
        state.Sequence = Interlocked.Increment(ref _sequence);
        _runs[state.Id] = state;
    }

    /// <summary>Takes back a stored run with the order number it had.</summary>
    public void Restore(OrchestrationRunState state)
    {
        _runs[state.Id] = state;
        var seen = Interlocked.Read(ref _sequence);
        if (state.Sequence > seen)
        {
            Interlocked.CompareExchange(ref _sequence, state.Sequence, seen);
        }
    }

    /// <summary>True while this very run is held, so a deleted one is not stored again.</summary>
    public bool Holds(OrchestrationRunState state) => _runs.TryGetValue(state.Id, out var held) && ReferenceEquals(held, state);

    /// <summary>Every held run; a waiting one whose cards ran out is stopped first.</summary>
    public IReadOnlyList<OrchestrationRunState> Held()
    {
        Prune();
        return _runs.Values.ToList();
    }

    /// <summary>The runs of one conversation of the owner.</summary>
    public IReadOnlyList<OrchestrationRunState> Conversation(int ownerId, Guid conversationId)
    {
        Prune();
        return _runs.Values.Where(run => run.OwnerId == ownerId && run.ConversationId == conversationId).OrderBy(run => run.Sequence).ToList();
    }

    public void Remove(int ownerId, Guid conversationId)
    {
        foreach (var (id, state) in _runs)
        {
            if (state.OwnerId == ownerId && state.ConversationId == conversationId)
            {
                _runs.TryRemove(id, out _);
            }
        }
    }

    /// <summary>The held conversations that work, wait or have a message after <paramref name="cutoff"/>.</summary>
    public List<Guid> LiveConversationIds(DateTime cutoff) =>
        _runs.Values.Where(run => run.IsUnfinished || run.LastMessageUtc > cutoff).Select(run => run.ConversationId).Distinct().ToList();

    /// <summary>The owner's run, or null when unknown, expired or another owner's.</summary>
    public OrchestrationRunState? Find(Guid runId, int ownerId)
    {
        Prune();
        if (!_runs.TryGetValue(runId, out var state) || state.OwnerId != ownerId)
        {
            return null;
        }

        state.TouchedUtc = clock.GetUtcNow().UtcDateTime;
        return state;
    }

    /// <summary>
    /// The owner's run that waits for a confirmation card, or null. A new request is refused while there is one; the caller holds the
    /// owner's work gate, so no run can turn to waiting meanwhile.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    public Guid? WaitingRunId(int ownerId)
    {
        Prune();
        return _runs.Values.FirstOrDefault(run => run.OwnerId == ownerId && run.Status == OrchestrationRunStatus.AwaitingConfirmation)?.Id;
    }

    /// <summary>
    /// The run ids of the owner's current conversation, oldest first, at most <see cref="MaxCurrentRuns"/>: the conversation of the
    /// newest run unless the owner closed it (a not-finished run is always the newest, because no run is started while one works or
    /// waits). Runs the owner closed are left out; when the list is too long, an unfinished run is kept first, then the newest.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    public IReadOnlyList<Guid> CurrentRunIds(int ownerId)
    {
        Prune();
        var runs = _runs.Values.Where(run => run.OwnerId == ownerId).ToList();
        var newest = runs.MaxBy(run => run.Sequence);
        if (newest is null || newest.Dismissed)
        {
            return [];
        }

        return runs
            .Where(run => run.ConversationId == newest.ConversationId && !run.Dismissed)
            .OrderByDescending(run => run.IsUnfinished)
            .ThenByDescending(run => run.Sequence)
            .Take(MaxCurrentRuns)
            .OrderBy(run => run.Sequence)
            .Select(run => run.Id)
            .ToList();
    }

    /// <summary>
    /// The runs of the owner that are still in memory, per conversation and oldest first, closed ones included. Reading them does not
    /// count as activity, so a list never keeps a run alive longer.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    public IReadOnlyList<IReadOnlyList<OrchestrationRunState>> AllConversations(int ownerId)
    {
        Prune();
        return _runs.Values
            .Where(run => run.OwnerId == ownerId)
            .GroupBy(run => run.ConversationId)
            .Select(runs => (IReadOnlyList<OrchestrationRunState>)runs.OrderBy(run => run.Sequence).ToList())
            .ToList();
    }

    /// <summary>The runs of the run's conversation up to and including it, the candidates a close of what the owner saw looks at.</summary>
    /// <param name="state">The newest run of that conversation the owner saw</param>
    public IReadOnlyList<OrchestrationRunState> ConversationThrough(OrchestrationRunState state) =>
        _runs.Values
            .Where(run => run.OwnerId == state.OwnerId && run.ConversationId == state.ConversationId && run.Sequence <= state.Sequence)
            .ToList();

    /// <summary>The segments of the owner's messages of the run's conversation still in memory, up to and including the run, oldest first.</summary>
    /// <param name="state">The run</param>
    public IReadOnlyList<IReadOnlyList<MessageSegment>> ConversationOwnerMessages(OrchestrationRunState state) =>
        _runs.Values
            .Where(run => run.OwnerId == state.OwnerId && run.ConversationId == state.ConversationId && run.Sequence <= state.Sequence)
            .OrderBy(run => run.Sequence)
            .Select(run => run.OwnerSegments)
            .ToList();

    /// <summary>The owner's work gate, or null while another run of the owner works.</summary>
    public async Task<OwnerWorkLease?> TryEnterAsync(int ownerId)
    {
        var gate = _gates.GetOrAdd(ownerId, _ => new SemaphoreSlim(1, 1));
        return await gate.WaitAsync(TimeSpan.FromMilliseconds(GateGraceMilliseconds)) ? new OwnerWorkLease(gate) : null;
    }

    private void Prune()
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var cutoff = KcConversationRetention.ExpiredAtOrBefore(now);
        foreach (var state in _runs.Values)
        {
            state.ExpireOverdue(now);
        }

        foreach (var conversation in _runs.Values.GroupBy(run => run.ConversationId))
        {
            if (conversation.All(run => !run.IsUnfinished) && conversation.Max(run => run.LastMessageUtc) <= cutoff)
            {
                foreach (var run in conversation)
                {
                    _runs.TryRemove(run.Id, out _);
                }
            }
        }
    }
}
