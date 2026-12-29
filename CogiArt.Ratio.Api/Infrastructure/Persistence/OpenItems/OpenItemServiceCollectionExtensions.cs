// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;

/// <summary>Registers the list "Still open": the last read (singleton), the reader, the store and the service (scoped, one request).</summary>
public static class OpenItemServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    public static IServiceCollection AddRatioOpenItems(this IServiceCollection services)
    {
        services.AddSingleton<OpenItemReadCache>();
        services.AddScoped<IOpenItemReader, OpenItemReader>();
        services.AddScoped<IOpenItemStore, OpenItemStore>();
        services.AddScoped<OpenItemService>();
        return services;
    }
}
