// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The runs of this process in memory (singleton), each visible only to the owner who started it, dropped after the library's run
/// lifetime without activity unless it still works; and one work gate per owner, so only one run works at a time. A run's background
/// work releases the gate right after it published its status, so entering waits up to <see cref="GateGraceMilliseconds"/> before it
/// answers busy (a client that saw the status never gets a stale busy). The order numbers start at the process start time in
/// milliseconds, so a page that outlives a restart still sorts new runs after the old ones it shows.
/// </summary>
/// <param name="clock">The time source</param>
/// <param name="common">The library options (its McpClient run lifetime)</param>
public sealed class OrchestrationRunStore(TimeProvider clock, IOptions<CogiArtCommonOptions> common)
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
    /// The run ids of the owner's current conversation, oldest first, at most <see cref="MaxCurrentRuns"/>: the newest conversation
    /// with a not-finished run, else the conversation of the newest run unless the owner closed it. Runs the owner closed are left out;
    /// when the list is too long, unfinished runs are kept first, then the newest.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    public IReadOnlyList<Guid> CurrentRunIds(int ownerId)
    {
        Prune();
        var runs = _runs.Values.Where(run => run.OwnerId == ownerId).ToList();
        var newest = runs.Where(run => run.IsUnfinished).MaxBy(run => run.Sequence) ?? runs.MaxBy(run => run.Sequence);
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
        var oldest = clock.GetUtcNow().UtcDateTime.AddMinutes(-common.Value.McpClient.RunLifetimeMinutes);
        foreach (var (id, state) in _runs)
        {
            if (state.TouchedUtc < oldest && state.Status != OrchestrationRunStatus.Working)
            {
                _runs.TryRemove(id, out _);
            }
        }
    }
}
