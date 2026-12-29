// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>The followed lines of "Still open": ids, times and ends, never a text of another app.</summary>
public interface IOpenItemStore
{
    Task<IReadOnlyList<OpenItem>> ListAsync(int ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// Notes what the apps said: follows new open entries, ends a line only when its app stated an end, follows it again when the app says it is open
    /// after all, lets untouched lines run out and deletes ended ones that are neither shown nor listed any more.
    /// </summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="reads">The reads; only those that succeeded count</param>
    /// <param name="cancellationToken">Ends the work</param>
    Task NoteAsync(int ownerId, IReadOnlyList<SourceRead> reads, CancellationToken cancellationToken);

    Task<OpenItemOutcome> DecideAsync(int ownerId, Guid itemId, OpenItemDecision decision, CancellationToken cancellationToken);
}
