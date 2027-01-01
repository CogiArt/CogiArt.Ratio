// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Confirm;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.Preferences;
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
/// Ratio's own page (<see cref="KcOwnPage"/>) and is refused before the decision begins. The one exception is a clear yes to a waiting
/// call that is stored as allowed there (<see cref="PendingConfirmationView.AllowedInFrame"/>): the internet search of the own Visus,
/// with exactly the words the card shows. For every decision the ids come from the route, the call that runs is exactly the one the library stored (never arguments of this request or of
/// the model). The library runs an approved call once, inside this request, under its own call deadline and the run's cancellation (the
/// owner's Cancel), never under the request's abort (a closed tab must not leave the outcome of a write unknown). A cancel before the
/// call left Ratio throws: the call did not run and its confirmation is used up (<see cref="ConfirmationInterruption.NotSent"/>); a
/// cancel after that comes back from the library as OutcomeUnknown; any other failure may have let it run
/// (<see cref="ConfirmationInterruption.MayHaveRun"/>; see <see cref="ConfirmationInterruptions"/>). Then the run continues in the background (a running Dictor job is waited for
/// there) and the route answers with the run's view at once. The result goes back to the run through the same filter as every result.
/// The page that shows several apps gets the owner's yes through the confirmation in a window of Ratio's own (<see cref="IKcConfirmSource"/>,
/// <c>run-{run id}-{pending id}</c>, ids without hyphens): it shows the tool and all stored arguments (<see cref="WaitingCallConfirmation"/>)
/// and the owner's click there allows exactly that call, through the same steps as the button here.
/// <c>OwnerConfirmationGuardTests</c> allows the library's confirmation methods in this file only.
/// </summary>
/// <param name="orchestration">The runs of the owner</param>
/// <param name="shownLanguage">Names the UI language of the confirmation page</param>
/// <param name="preferences">Names the UI language of the owner where the page names none</param>
/// <param name="logger">Ids only</param>
public sealed partial class OwnerConfirmationEndpoint(
    OrchestrationService orchestration, KcConfirmLanguage shownLanguage, OwnerPreferenceService preferences, ILogger<OrchestrationService> logger)
    : IKcConfirmSource
{
    private const string IdFormat = "N";

    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioOwnerConfirmation(IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Confirmation, DecideAsync).WithWriteKind(KcWriteKind.Ordinary)).AllowRecoveryRestrictedSession();
        return app;
    }

    public async Task<KcConfirmation?> FindAsync(string reference, CancellationToken cancellationToken) =>
        IdsOf(reference) is var (runId, pendingId)
        && await orchestration.FindAsync(runId, 0, withMemory: false, cancellationToken) is { Status: OrchestrationRunStatus.AwaitingConfirmation } run
        && run.Pending.FirstOrDefault(waiting => waiting.Id == pendingId) is { } pending
            ? WaitingCallConfirmation.Of(runId, pending, shownLanguage.Value ?? (await preferences.GetAsync(cancellationToken)).Language)
            : null;

    public async Task<KcConfirmResult> ConfirmAsync(string reference, KcConfirmation shown, CancellationToken cancellationToken)
    {
        if (IdsOf(reference) is not var (runId, pendingId) || await FindAsync(reference, cancellationToken) is not { } current)
        {
            return KcConfirmResult.Gone;
        }

        // A waiting call never changes under its id: what is compared here is what the decision below runs.
        if (current != shown)
        {
            return KcConfirmResult.Changed;
        }

        var started = await orchestration.BeginDecisionAsync(runId, pendingId);
        if (started.Lease is not { } lease)
        {
            return started.Refusal == OrchestrationRefusal.Busy ? KcConfirmResult.Changed : KcConfirmResult.Gone;
        }

        using (lease)
        {
            await orchestration.NoteOwnerActAsync(lease, approved: true);
            await orchestration.ContinueDecisionAsync(lease, await RunDecisionAsync(lease, approved: true, logger), cancellationToken);
            return lease.Run is null ? KcConfirmResult.Gone : KcConfirmResult.Done;
        }
    }

    private static async Task<IResult> DecideAsync(
        Guid runId, Guid pendingId, HttpContext http, OrchestrationService orchestration, IOptions<JsonOptions> json,
        ILogger<OrchestrationService> logger, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<ConfirmationInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision != ConfirmationDecision.Decline && KcOwnPage.IsElsewhere(http))
        {
            var allowed = input?.Decision == ConfirmationDecision.Approve
                ? await AllowedInFrameAsync(orchestration, runId, pendingId, cancellationToken)
                : false;
            if (allowed != true)
            {
                // A question that no longer waits gets the usual answer: the own page would have nothing to show either.
                return allowed is null ? RunEndpointConventions.Refused(OrchestrationRefusal.NotFound) : RunEndpointConventions.OwnPage(http);
            }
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
            await orchestration.NoteOwnerActAsync(lease, decision == ConfirmationDecision.Approve);
            var outcome = await RunDecisionAsync(lease, decision == ConfirmationDecision.Approve, logger);
            return Results.Ok(restricted
                ? await orchestration.EndDecisionAsync(lease, cancellationToken)
                : await orchestration.ContinueDecisionAsync(lease, outcome, cancellationToken));
        }
    }

    /// <returns>Whether the waiting question is stored as allowed there; null where no such question waits</returns>
    private static async Task<bool?> AllowedInFrameAsync(
        OrchestrationService orchestration, Guid runId, Guid pendingId, CancellationToken cancellationToken) =>
        await orchestration.FindAsync(runId, 0, withMemory: false, cancellationToken) is { Status: OrchestrationRunStatus.AwaitingConfirmation } run
            ? run.Pending.FirstOrDefault(waiting => waiting.Id == pendingId)?.AllowedInFrame
            : null;

    private static async Task<OwnerDecisionOutcome> RunDecisionAsync(
        OrchestrationDecisionLease lease, bool approved, ILogger<OrchestrationService> logger)
    {
        McpClientCallResult? confirmed = null;
        var interruption = ConfirmationInterruption.None;
        if (lease.Run is { } run)
        {
            try
            {
                if (approved)
                {
                    confirmed = await run.ConfirmAsync(lease.PendingId, lease.State.Cancellation);
                }
                else
                {
                    await run.DeclineAsync(lease.PendingId, CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning("Owner decision on run {RunId} failed with {ExceptionType}", lease.State.Id, exception.GetType().Name);
                interruption = approved ? ConfirmationInterruptions.Of(exception, lease.State.Cancellation) : ConfirmationInterruption.None;
            }
        }

        return new OwnerDecisionOutcome(approved, confirmed, interruption);
    }

    private static (Guid RunId, Guid PendingId)? IdsOf(string reference) =>
        ReferenceRegex().Match(reference) is { Success: true } match
            ? (Guid.ParseExact(match.Groups[1].Value, IdFormat), Guid.ParseExact(match.Groups[2].Value, IdFormat))
            : null;

    [GeneratedRegex(@"\Arun-([0-9a-f]{32})-([0-9a-f]{32})\z")]
    private static partial Regex ReferenceRegex();
}
