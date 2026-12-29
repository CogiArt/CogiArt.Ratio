// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;

/// <summary>
/// The guess an activation of the memory consumes: its run is locked and the guess marked for removal, so the item and the removal
/// are saved together. Called by that activation alone, inside its transaction.
/// </summary>
internal static class GuessActivation
{
    /// <param name="db">The context, inside a transaction</param>
    /// <param name="ownerId">The owner</param>
    /// <param name="guessId">The guess the owner said yes to</param>
    /// <returns>False when no shown guess waits under this id</returns>
    internal static async Task<bool> TakeAsync(RatioDbContext db, int ownerId, Guid guessId, CancellationToken cancellationToken)
    {
        await EvidenceRunLock.TakeAsync(db, ownerId, guessId, cancellationToken);
        var guess = await db.Set<MemoryGuess>().AsNoTracking().SingleOrDefaultAsync(
            row => row.Id == guessId && row.OwnerId == ownerId && row.State == GuessState.Waiting && row.ShownUtc != null,
            cancellationToken);
        if (guess is null)
        {
            return false;
        }

        db.Remove(guess);
        return true;
    }
}
