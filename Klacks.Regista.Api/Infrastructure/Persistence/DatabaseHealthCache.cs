// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Keeps the last answer of the database probe of the anonymous health route for <see cref="FreshForSeconds"/> seconds, so a flood of
/// anonymous calls opens at most one connection per that time: within it every caller gets the stored answer, and parallel callers
/// after it wait for one probe instead of starting their own. Singleton. Taken from Pennino's <c>DatabaseHealthCache</c>.
/// </summary>
/// <param name="time">The clock that decides whether the stored answer is still fresh</param>
public sealed class DatabaseHealthCache(TimeProvider time)
{
    public const int FreshForSeconds = 2;

    private static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(FreshForSeconds);

    private readonly SemaphoreSlim _probeGate = new(1, 1);
    private bool _reachable;
    private DateTimeOffset? _probedAt;

    /// <summary>The stored answer while it is fresh, otherwise the answer of <paramref name="probe"/>, which is then stored.</summary>
    /// <param name="probe">Asks the database whether it answers a connection</param>
    /// <param name="cancellationToken">Ends the wait and the probe</param>
    public async Task<bool> GetAsync(Func<CancellationToken, Task<bool>> probe, CancellationToken cancellationToken)
    {
        await _probeGate.WaitAsync(cancellationToken);
        try
        {
            if (_probedAt is { } probedAt && time.GetUtcNow() - probedAt < FreshFor)
            {
                return _reachable;
            }

            _reachable = await probe(cancellationToken);
            _probedAt = time.GetUtcNow();
            return _reachable;
        }
        finally
        {
            _probeGate.Release();
        }
    }
}
