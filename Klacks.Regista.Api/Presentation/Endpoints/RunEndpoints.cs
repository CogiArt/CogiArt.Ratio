// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Common.Api.Auth.Web;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The owner's run routes: <c>POST api/runs</c> takes a request, starts its run in the background and answers at once with the run's
/// view (status Working); <c>GET api/runs/{runId}?after=n</c> reads it again with the messages from the cursor <c>n</c> on, which the UI
/// polls while the run works (also with a recovery session); <c>POST api/runs/{runId}/cancel</c> is the owner's cancel. Deciding on a
/// waiting call is <see cref="OwnerConfirmationEndpoint"/>, nowhere else.
/// </summary>
public static class RunEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRegistaRuns(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Runs, StartAsync));
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Run, ReadAsync)).AllowRecoveryRestrictedSession();
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Cancel, CancelAsync));
        return app;
    }

    private static async Task<IResult> StartAsync(
        HttpContext http, OrchestrationService orchestration, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<RunInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input is null)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        if (RunInputSegments.Of(input) is not { } segments)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var started = await orchestration.StartAsync(segments, input.ContinueRunId);
        return started.View is { } view ? Results.Ok(view) : RunEndpointConventions.Refused(started.Refusal);
    }

    private static async Task<IResult> ReadAsync(Guid runId, int? after, HttpContext http, OrchestrationService orchestration)
    {
        if (after is < 0)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var withMemory = OwnerSessionFeature.Of(http) is not { RecoveryRestricted: true };
        return await orchestration.FindAsync(runId, after ?? 0, withMemory, http.RequestAborted) is { } view ? Results.Ok(view) : Results.NotFound();
    }

    private static async Task<IResult> CancelAsync(Guid runId, HttpContext http, OrchestrationService orchestration) =>
        await orchestration.CancelAsync(runId, http.RequestAborted) is { } view ? Results.Ok(view) : Results.NotFound();
}
