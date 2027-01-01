// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Registers the orchestration: its caps from the configuration section <see cref="RatioOrchestrationOptions.SectionName"/>
/// (checked at start), the run store (singleton), the background runner (singleton and hosted service, so shutdown ends every run),
/// the request side and the loop (both scoped: one owner request, one piece of background work).
/// </summary>
public static class OrchestrationServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    /// <param name="configuration">The app's configuration</param>
    public static IServiceCollection AddRatioOrchestration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RatioOrchestrationOptions>()
            .Bind(configuration.GetSection(RatioOrchestrationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<OrchestrationRunStore>();
        services.AddSingleton<IActionCallBuilder, ActionCallBuilder>();
        services.AddSingleton<ActionRecordArchive>();
        services.AddSingleton<IActionRecordArchive>(provider => provider.GetRequiredService<ActionRecordArchive>());
        services.AddSingleton<ActionRecorder>();
        services.AddSingleton<IConversationArchive, ConversationArchive>();
        services.AddHostedService<ConversationKeeper>();
        services.AddSingleton<OrchestrationRunner>();
        services.AddHostedService(provider => provider.GetRequiredService<OrchestrationRunner>());
        services.AddScoped<AboutMeModelReader>();
        services.AddScoped<OrchestrationService>();
        services.AddScoped<OrchestrationRunLoop>();
        services.AddScoped<ReadinessReader>();
        services.AddScoped<WaitingToolReader>();
        return services;
    }
}
