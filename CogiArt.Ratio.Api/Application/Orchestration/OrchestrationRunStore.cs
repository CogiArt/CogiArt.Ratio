// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The runs of this process in memory (singleton), each visible only to the owner who started it, dropped after the library's run
/// lifetime without activity unless it still works; and one work gate per owner, so only one run works at a time. A run's background
/// work releases the gate right after it published its status, so entering waits up to <see cref="GateGraceMilliseconds"/> before it
/// answers busy (a client that saw the status never gets a stale busy).
/// </summary>
/// <param name="clock">The time source</param>
/// <param name="common">The library options (its McpClient run lifetime)</param>
public sealed class OrchestrationRunStore(TimeProvider clock, IOptions<CogiArtCommonOptions> common)
{
    public const int GateGraceMilliseconds = 1_000;

    private readonly ConcurrentDictionary<Guid, OrchestrationRunState> _runs = new();
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _gates = new();
    private long _sequence;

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
