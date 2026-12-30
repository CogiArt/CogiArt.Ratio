// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Promises;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;

/// <summary>
/// Registers the promises: the store and the state (scoped), the runner and the daily tidy (singleton) and the background service. The
/// model calls come from the registration of the weekly reading.
/// </summary>
public static class PromiseServiceCollectionExtensions
{
    public static IServiceCollection AddRatioPromises(this IServiceCollection services)
    {
        services.AddScoped<IPromiseStore, PromiseStore>();
        services.AddScoped<PromiseStateReader>();
        services.AddScoped<PromiseOffers>();
        services.AddSingleton<PromiseTidy>();
        services.AddSingleton<PromiseRunner>();
        services.AddSingleton<PromiseWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<PromiseWorker>());
        return services;
    }
}
