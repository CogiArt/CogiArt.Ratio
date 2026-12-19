// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;

namespace Klacks.Regista.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// Registers the memory: the store (scoped, one database context) and the pass (scoped).
/// </summary>
public static class MemoryServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    public static IServiceCollection AddRegistaMemory(this IServiceCollection services)
    {
        services.AddScoped<IMemoryStore, MemoryStore>();
        services.AddScoped<MemoryPass>();
        return services;
    }
}
