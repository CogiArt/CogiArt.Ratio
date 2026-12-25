// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// Hard rule 2: the only place in Ratio that confirms or declines a waiting tool call of another app
/// (<c>POST api/runs/{runId}/confirmations/{pendingId}</c> with <c>{"decision": "Approve" | "Decline"}</c>). It is reached only by the
/// owner's click in the UI: the owner's cookie session, the request guard header and the library's Origin rule. A session opened with a
/// recovery code may only decline: anything else is refused before the decision begins, so the call keeps waiting, and its decline ends
/// the run instead of continuing it. A page that shows several apps may only decline as well: anything but a clear decline is done on
/// Ratio's own page (<see cref="KcOwnPage"/>) and is refused before the decision begins. For every decision the ids come from the route, the call that runs is exactly the one the library stored (never arguments of this request or of
/// the model). The library runs an approved call once, inside this request, under its own call deadline and the run's cancellation (the
/// owner's Cancel), never under the request's abort (a closed tab must not leave the outcome of a write unknown). A cancel before the
/// call left Ratio throws: the call did not run and its confirmation is used up (<see cref="ConfirmationInterruption.NotSent"/>); a
/// cancel after that comes back from the library as OutcomeUnknown; any other failure may have let it run
/// (<see cref="ConfirmationInterruption.MayHaveRun"/>; see <see cref="ConfirmationInterruptions"/>). Then the run continues in the background (a running Dictor job is waited for
/// there) and the route answers with the run's view at once. The result goes back to the run through the same filter as every result.
/// <c>OwnerConfirmationGuardTests</c> allows the library's confirmation methods in this file only.
/// </summary>
public static class OwnerConfirmationEndpoint
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioOwnerConfirmation(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Confirmation, DecideAsync).WithWriteKind(KcWriteKind.Ordinary)).AllowRecoveryRestrictedSession();
        return app;
    }

    private static async Task<IResult> DecideAsync(
        Guid runId, Guid pendingId, HttpContext http, OrchestrationService orchestration, IOptions<JsonOptions> json,
        ILogger<OrchestrationService> logger, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<ConfirmationInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision != ConfirmationDecision.Decline && KcOwnPage.IsElsewhere(http))
        {
            return RunEndpointConventions.OwnPage(http);
        }

        if (input?.Decision is not { } decision)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var restricted = OwnerSessionFeature.Of(http) is { RecoveryRestricted: true };
        if (restricted && decision != ConfirmationDecision.Decline)
        {
            http.Response.Headers[KcRecoveryRestriction.HeaderName] = KcRecoveryRestriction.HeaderValue;
            return Results.StatusCode(StatusCodes.Status403Forbidden);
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
            var interruption = ConfirmationInterruption.None;
            if (lease.Run is { } run)
            {
                try
                {
                    if (approved)
                    {
                        confirmed = await run.ConfirmAsync(pendingId, lease.State.Cancellation);
                    }
                    else
                    {
                        await run.DeclineAsync(pendingId, CancellationToken.None);
                    }
                }
                catch (Exception exception)
                {
                    logger.LogWarning("Owner decision on run {RunId} failed with {ExceptionType}", runId, exception.GetType().Name);
                    interruption = approved ? ConfirmationInterruptions.Of(exception, lease.State.Cancellation) : ConfirmationInterruption.None;
                }
            }

            if (restricted)
            {
                return Results.Ok(await orchestration.EndDecisionAsync(lease, cancellationToken));
            }

            return Results.Ok(await orchestration.ContinueDecisionAsync(lease, new OwnerDecisionOutcome(approved, confirmed, interruption), cancellationToken));
        }
    }
}
