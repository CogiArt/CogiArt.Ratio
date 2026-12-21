// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// Registers the memory: the owner locks (singleton), the store (scoped, one database context), the pass (scoped) and the pass runner (singleton and hosted service;
/// registered after the orchestration, so it stops before the runs are cancelled, and a pass launched while stopping notes nothing).
/// </summary>
public static class MemoryServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    public static IServiceCollection AddRatioMemory(this IServiceCollection services)
    {
        services.AddSingleton<MemoryOwnerLocks>();
        services.AddScoped<IMemoryStore, MemoryStore>();
        services.AddScoped<MemoryPass>();
        services.AddSingleton<MemoryPassRunner>();
        services.AddHostedService(provider => provider.GetRequiredService<MemoryPassRunner>());
        return services;
    }
}
