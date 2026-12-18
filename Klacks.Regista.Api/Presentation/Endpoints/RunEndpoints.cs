// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The owner's run routes: <c>POST api/runs</c> takes a request and works it inside the HTTP request until the run answers, stops or
/// waits for the owner's click (the library's run handle belongs to the request), and returns the run's view; <c>GET api/runs/{runId}</c>
/// reads it again (also with a recovery session). Deciding on a waiting call is <see cref="OwnerConfirmationEndpoint"/>, nowhere else.
/// </summary>
public static class RunEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRegistaRuns(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Runs, StartAsync));
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Run, Read)).AllowRecoveryRestrictedSession();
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

        var started = await orchestration.StartAsync(input.Message, input.ContinueRunId, cancellationToken);
        return started.View is { } view ? Results.Ok(view) : RunEndpointConventions.Refused(started.Refusal);
    }

    private static IResult Read(Guid runId, OrchestrationService orchestration) =>
        orchestration.Find(runId) is { } view ? Results.Ok(view) : Results.NotFound();
}
