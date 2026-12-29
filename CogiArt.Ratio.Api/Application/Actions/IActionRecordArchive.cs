// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>The stored record of actions. It is written, counted and deleted; nothing else reads it (the deletion of
/// one conversation's rows is part of the conversations' own persistence).</summary>
public interface IActionRecordArchive
{
    /// <summary>Stores what of the run's record is not stored yet. A failure is logged and never thrown.</summary>
    Task SaveAsync(OrchestrationRunState state);

    /// <summary>Stores what changed in any held run without its work, such as an expired card. Never throws for a run. One time limit
    /// holds for all of them; what is not stored within it stays to be stored.</summary>
    Task SaveChangedAsync();

    /// <summary>Deletes the owner's whole record, stored and held.</summary>
    Task DeleteAllAsync(int ownerId);

    Task<int> CountAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>After a start: what was stored as working or waiting was interrupted.</summary>
    Task SettleInterruptedAsync(CancellationToken cancellationToken);

    Task DeleteExpiredAsync(CancellationToken cancellationToken);
}
