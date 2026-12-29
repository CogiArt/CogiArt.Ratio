// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Reading;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;

/// <summary>
/// Registers the weekly reading: the store and its readers (scoped), the model calls and the runner (singleton) and the background
/// service, registered after the orchestration, so the stored conversations are loaded before it looks.
/// </summary>
public static class LongTurnServiceCollectionExtensions
{
    public static IServiceCollection AddRatioLongTurnReading(this IServiceCollection services)
    {
        services.AddScoped<IReadingStore, ReadingStore>();
        services.AddScoped<GuessReader>();
        services.AddScoped<LongTurnStateReader>();
        services.AddSingleton<ReadingModel>();
        services.AddSingleton<LongTurnReadingRunner>();
        services.AddSingleton<LongTurnReadingWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<LongTurnReadingWorker>());
        return services;
    }
}
