// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// The record of one run in memory, guarded by its own lock (the owner's cancel and an expiring card reach it without the work gate).
/// It remembers what is stored, so a row is written again only after it changed, and a record the owner deleted is not written again.
/// </summary>
public sealed class RunActionRecord
{
    private readonly object _sync = new();
    private readonly List<ActionEntry> _entries = [];
    private int _ordinal;
    private (OrchestrationRunStatus Status, OrchestrationStopReason StopReason)? _saved;

    internal int NextOrdinal() => Interlocked.Increment(ref _ordinal);

    internal void Add(ActionEntry entry)
    {
        lock (_sync)
        {
            _entries.Add(entry);
        }
    }

    internal bool Holds(Guid pendingId)
    {
        lock (_sync)
        {
            return _entries.Any(entry => entry.PendingId == pendingId);
        }
    }

    internal void Change(ActionEntry entry, Action<ActionCall> change)
    {
        lock (_sync)
        {
            change(entry.Call);
            entry.Revision++;
        }
    }

    internal void ChangePending(Guid pendingId, Action<ActionCall> change)
    {
        lock (_sync)
        {
            foreach (var entry in _entries.Where(entry => entry.PendingId == pendingId))
            {
                change(entry.Call);
                entry.Revision++;
            }
        }
    }

    /// <summary>The run has ended: a call that still waits did not run.</summary>
    /// <param name="expired">True when the cards or the run ran out</param>
    internal void SettleWaiting(bool expired)
    {
        lock (_sync)
        {
            foreach (var entry in _entries.Where(entry => entry.Call.Outcome == ActionCallOutcome.Waiting))
            {
                entry.Call.Outcome = ActionCallOutcome.NotRun;
                entry.Call.OwnerAct = expired ? ActionOwnerAct.Expired : entry.Call.OwnerAct;
                entry.Revision++;
            }
        }
    }

    /// <summary>The owner deleted the record.</summary>
    internal void Forget()
    {
        lock (_sync)
        {
            _entries.Clear();
            _saved = null;
        }
    }

    internal ActionSnapshot? Unsaved(OrchestrationRunStatus status, OrchestrationStopReason stopReason)
    {
        lock (_sync)
        {
            var writes = _entries.Where(entry => entry.Revision != entry.SavedRevision)
                .Select(entry => new ActionWrite(entry, entry.Call with { }, entry.Revision, entry.SavedRevision == 0))
                .ToList();
            return _entries.Count == 0 || (writes.Count == 0 && _saved == (status, stopReason))
                ? null
                : new ActionSnapshot(status, stopReason, writes);
        }
    }

    internal void Saved(ActionSnapshot snapshot)
    {
        lock (_sync)
        {
            foreach (var write in snapshot.Writes)
            {
                write.Entry.SavedRevision = write.Revision;
            }

            _saved = (snapshot.Status, snapshot.StopReason);
        }
    }
}
