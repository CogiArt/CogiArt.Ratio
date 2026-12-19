// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Healthy when the database answers a connection (EF Core <c>CanConnectAsync</c>, one pooled connection, no query on a table); the
/// answer is shared for a short time through <see cref="DatabaseHealthCache"/>, so the anonymous route cannot open a connection per
/// call. Any failure is plain Unhealthy, without a description and without the exception, so nothing about the database or its address
/// reaches the answer of the health route.
/// </summary>
/// <param name="context">The database context of the health check's scope</param>
/// <param name="cache">The shared recent answer</param>
public sealed class DatabaseHealthCheck(RegistaDbContext context, DatabaseHealthCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext healthCheckContext, CancellationToken cancellationToken = default)
    {
        var reachable = await cache.GetAsync(CanConnectAsync, cancellationToken);
        return reachable ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }

    private async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await context.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
