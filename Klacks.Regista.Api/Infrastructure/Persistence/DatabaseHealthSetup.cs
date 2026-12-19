// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Registers the one health check of Regista, <see cref="CheckName"/>: <see cref="DatabaseHealthCheck"/> with at most
/// <see cref="TimeoutSeconds"/> seconds, its answer shared through the singleton <see cref="DatabaseHealthCache"/>.
/// </summary>
public static class DatabaseHealthSetup
{
    public const string CheckName = "database";
    public const int TimeoutSeconds = 5;

    /// <param name="services">The service collection that receives the health check</param>
    public static IServiceCollection AddRegistaDatabaseHealth(this IServiceCollection services)
    {
        services.AddSingleton<DatabaseHealthCache>();
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>(CheckName, timeout: TimeSpan.FromSeconds(TimeoutSeconds));
        return services;
    }
}
