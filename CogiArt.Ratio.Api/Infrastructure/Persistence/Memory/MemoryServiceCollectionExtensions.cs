// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;

/// <summary>
/// Registers the memory: the owner locks (singleton), the store (scoped, one database context), the pass (scoped) and the pass runner (singleton and hosted service;
/// registered after the orchestration, so it stops before the runs are cancelled, and a pass launched while stopping notes nothing),
/// and the meaning search: the vector context on the main context's database, its start check, the store, the search, the background
/// job and the embedding model (the ONNX model when a model folder is configured, else none).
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
        services.AddDbContext<VectorDbContext>((provider, options) => VectorDatabaseSetup.Configure(
            options, RelationalOptionsExtension.Extract(provider.GetRequiredService<DbContextOptions<RatioDbContext>>()).ConnectionString!));
        services.AddSingleton<MemoryVectorStatus>();
        services.AddSingleton<IEmbeddingModel>(CreateEmbeddingModel);
        services.AddScoped<VectorDatabaseStart>();
        services.AddScoped<IMemoryVectorStore, MemoryVectorStore>();
        services.AddScoped<MemoryEmbeddingPass>();
        services.AddScoped<MemoryVectorSearch>();
        services.AddScoped<MemoryMeaningRecall>();
        services.AddScoped<MemorySearchSentence>();
        services.AddSingleton<MemorySearchSentencePause>();
        services.AddScoped<IMemoryUse, MemoryUse>();
        services.AddSingleton<MemoryEmbeddingFailures>();
        services.AddSingleton<MemoryQueryGate>();
        services.AddHostedService<MemoryEmbeddingWorker>();
        return services;
    }

    private static IEmbeddingModel CreateEmbeddingModel(IServiceProvider provider)
    {
        var directory = provider.GetRequiredService<IConfiguration>()[RatioEmbeddingSettings.ModelDirectoryKey];
        return string.IsNullOrWhiteSpace(directory)
            ? new NoEmbeddingModel()
            : new OnnxEmbeddingModel(
                directory, provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<ILogger<OnnxEmbeddingModel>>());
    }
}
