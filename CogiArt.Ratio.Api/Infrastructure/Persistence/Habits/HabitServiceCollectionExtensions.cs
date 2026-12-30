// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Habits;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;

/// <summary>
/// Registers the reading for habits: the store and its reader (scoped), the runner (singleton) and the background service. The model
/// calls come from the registration of the weekly reading.
/// </summary>
public static class HabitServiceCollectionExtensions
{
    public static IServiceCollection AddRatioHabits(this IServiceCollection services)
    {
        services.AddScoped<IHabitStore, HabitStore>();
        services.AddScoped<HabitStateReader>();
        services.AddSingleton<HabitRunner>();
        services.AddSingleton<HabitWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<HabitWorker>());
        return services;
    }
}
