// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// Asks a guard about one sentence several times, one after the other. The first answer that is not clearly free ends it; the sentence
/// is to be kept only when every answer was clearly free.
/// </summary>
public static class GuardRounds
{
    /// <param name="times">How often the guard is asked at most</param>
    /// <param name="isFree">One call of the guard; true only for a clearly free answer</param>
    /// <param name="cancellationToken">Ends the asking; it then throws</param>
    public static async Task<bool> FreeEveryTimeAsync(
        int times, Func<CancellationToken, Task<bool>> isFree, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(times);
        for (var asked = 0; asked < times; asked++)
        {
            if (!await isFree(cancellationToken))
            {
                return false;
            }
        }

        return true;
    }
}
