// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's route <c>GET api/readiness</c>: what is missing before the next request (also with a recovery session).
/// </summary>
public static class ReadinessEndpoint
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioReadiness(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Readiness, ReadAsync)).AllowRecoveryRestrictedSession();
        return app;
    }

    private static async Task<IResult> ReadAsync(ReadinessReader readiness, CancellationToken cancellationToken) =>
        Results.Ok(await readiness.ReadAsync(cancellationToken));
}
