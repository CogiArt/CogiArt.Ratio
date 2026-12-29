// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>Reads what is open in the connected apps, without a model.</summary>
public interface IOpenItemReader
{
    /// <param name="notesToAsk">Notes of Auditus Ratio follows or shows as ended; the first of them that no list holds are asked for singly</param>
    /// <param name="cancellationToken">Ends the read</param>
    Task<IReadOnlyList<SourceRead>> ReadAsync(IReadOnlyList<Guid> notesToAsk, CancellationToken cancellationToken);
}
