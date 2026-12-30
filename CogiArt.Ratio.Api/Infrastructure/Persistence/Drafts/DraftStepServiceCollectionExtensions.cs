// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Drafts;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;

/// <summary>Registers the steps on Dictor's drafts and the question after a change of one.</summary>
public static class DraftStepServiceCollectionExtensions
{
    public static IServiceCollection AddRatioDraftSteps(this IServiceCollection services)
    {
        services.AddScoped<IDraftStepStore, DraftStepStore>();
        services.AddScoped<CorrectionAsker>();
        services.AddSingleton<DraftStepRecorder>();
        return services;
    }
}
