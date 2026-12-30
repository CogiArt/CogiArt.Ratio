// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// Asks the guard about one line up to <see cref="PromiseLimits.GuardAsks"/> times, one after the other. The first answer that is not
/// clearly free ends it; the line is to be kept only when every answer was clearly free.
/// </summary>
public static class PromiseGuardRounds
{
    /// <param name="ask">One call of the guard about the line, read to its verdict</param>
    /// <param name="cancellationToken">Ends the asking; it then throws</param>
    public static async Task<bool> FreeEveryTimeAsync(
        Func<CancellationToken, Task<PromiseGuardVerdict>> ask, CancellationToken cancellationToken)
    {
        for (var asked = 0; asked < PromiseLimits.GuardAsks; asked++)
        {
            if (await ask(cancellationToken) != PromiseGuardVerdict.Free)
            {
                return false;
            }
        }

        return true;
    }
}
