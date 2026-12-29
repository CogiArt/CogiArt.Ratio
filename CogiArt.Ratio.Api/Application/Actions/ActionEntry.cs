// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>One attempted call of a run while it is held in memory. Changed only by <see cref="RunActionRecord"/>.</summary>
/// <param name="call">The row</param>
/// <param name="arguments">Its argument rows; written once, never changed</param>
public sealed class ActionEntry(ActionCall call, IReadOnlyList<ActionCallArgument> arguments)
{
    public ActionCall Call { get; } = call;

    public IReadOnlyList<ActionCallArgument> Arguments { get; } = arguments;

    /// <summary>The waiting call it stands for, in memory only.</summary>
    public Guid? PendingId { get; internal set; }

    internal int Revision { get; set; } = 1;

    /// <summary>The revision that is stored; 0 while the row is not stored at all.</summary>
    internal int SavedRevision { get; set; }
}
