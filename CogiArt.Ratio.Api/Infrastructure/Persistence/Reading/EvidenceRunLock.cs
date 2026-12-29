// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;

/// <summary>
/// Locks the runs behind the owner's guesses against deletion, in the order of their ids, before a transaction touches the evidence:
/// a deletion of a conversation locks run first and evidence second, so an answer must take the same order.
/// </summary>
internal static class EvidenceRunLock
{
    /// <param name="db">The context, inside a transaction</param>
    /// <param name="ownerId">The owner</param>
    /// <param name="guessId">One guess, or null for all of the owner's</param>
    internal static async Task TakeAsync(RatioDbContext db, int ownerId, Guid? guessId, CancellationToken cancellationToken)
    {
        var all = guessId is null;
        var one = guessId ?? Guid.Empty;
        await db.Database
            .SqlQuery<Guid>(
                $"""
                SELECT run.id AS "Value" FROM conversation_runs run
                JOIN memory_guess_evidence evidence ON evidence.run_id = run.id
                JOIN memory_guesses guess ON guess.id = evidence.guess_id
                WHERE guess.owner_id = {ownerId} AND ({all} OR guess.id = {one})
                ORDER BY run.id
                FOR KEY SHARE OF run
                """)
            .ToListAsync(cancellationToken);
    }
}
