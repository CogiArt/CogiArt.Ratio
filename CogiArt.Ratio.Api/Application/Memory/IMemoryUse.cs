// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Notes that items went into a prompt (when last, how often). It changes nothing else of an item.
/// </summary>
public interface IMemoryUse
{
    /// <param name="ownerId">The owner of the items</param>
    /// <param name="itemIds">The items in the prompt</param>
    /// <param name="cancellationToken">Ends the statement</param>
    Task NoteAsync(int ownerId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken);
}
