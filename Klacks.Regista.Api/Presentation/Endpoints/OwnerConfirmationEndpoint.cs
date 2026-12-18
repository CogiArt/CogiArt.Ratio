// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Run;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// Hard rule 2: the only place in Regista that confirms or declines a waiting tool call of another app
/// (<c>POST api/runs/{runId}/confirmations/{pendingId}</c> with <c>{"decision": "Approve" | "Decline"}</c>). It is reached only by the
/// owner's click in the UI: the owner's cookie session without recovery restriction, the request guard header and the library's Origin
/// rule; the ids come from the route, the call that runs is exactly the one the library stored (never arguments of this request or of
/// the model). The library runs an approved call once, inside this request, under its own call deadline and not under the request's
/// abort (a closed tab must not leave the outcome of a write unknown); then the run continues in the background (a running Pennino job
/// is waited for there) and the route answers with the run's view at once. The result goes back to the run through the same filter as
/// every result.
/// <c>OwnerConfirmationGuardTests</c> allows the library's confirmation methods in this file only.
/// </summary>
public static class OwnerConfirmationEndpoint
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRegistaOwnerConfirmation(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Confirmation, DecideAsync));
        return app;
    }

    private static async Task<IResult> DecideAsync(
        Guid runId, Guid pendingId, HttpContext http, OrchestrationService orchestration, IOptions<JsonOptions> json,
        ILogger<OrchestrationService> logger, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<ConfirmationInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision is not { } decision)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var started = await orchestration.BeginDecisionAsync(runId, pendingId);
        if (started.Lease is not { } lease)
        {
            return RunEndpointConventions.Refused(started.Refusal);
        }

        using (lease)
        {
            var approved = decision == ConfirmationDecision.Approve;
            McpClientCallResult? confirmed = null;
            var interrupted = false;
            if (lease.Run is { } run)
            {
                try
                {
                    if (approved)
                    {
                        confirmed = await run.ConfirmAsync(pendingId, CancellationToken.None);
                    }
                    else
                    {
                        await run.DeclineAsync(pendingId, CancellationToken.None);
                    }
                }
                catch (Exception exception)
                {
                    logger.LogWarning("Owner decision on run {RunId} failed with {ExceptionType}", runId, exception.GetType().Name);
                    interrupted = approved;
                }
            }

            return Results.Ok(orchestration.ContinueDecision(lease, approved, confirmed, interrupted));
        }
    }
}
