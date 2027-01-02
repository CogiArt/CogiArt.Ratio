// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's run routes: <c>POST api/runs</c> takes a request, starts its run in the background and answers at once with the run's
/// view (status Working); <c>GET api/runs/{runId}?after=n</c> reads it again with the messages from the cursor <c>n</c> on, which the UI
/// polls while the run works (also with a recovery session); <c>POST api/runs/{runId}/cancel</c> is the owner's cancel. <c>GET api/runs/current</c> names the runs of the current conversation (204 when none; also with a recovery session) and
/// <c>POST api/runs/current/close</c> <c>{runIds}</c> records that the owner started a new conversation. <c>GET api/conversations</c>
/// lists the conversations in memory, closed ones included (a recovery session only the current one).
/// <c>POST api/conversations/{id}/about-me</c> reads what that conversation suggests for «About me» (a POST, because it may cost a
/// model call); nothing of it is kept. Deciding on a
/// waiting call is <see cref="OwnerConfirmationEndpoint"/>, nowhere else.
/// A new conversation may ask for help with an open line (<c>helpWithPromiseId</c>):
/// the run then gets a fixed instruction and its use is counted; any other id starts the run without it and says so (<c>helpDropped</c>).
/// </summary>
public static class RunEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioRuns(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Runs, StartAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Run, ReadAsync)).AllowRecoveryRestrictedSession();
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.Cancel, CancelAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Current, Current)).AllowRecoveryRestrictedSession();
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.CloseCurrent, CloseAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapGet(RunRoutes.Conversations, Conversations)).AllowRecoveryRestrictedSession();
        RunEndpointConventions.Owner(app.MapPost(RunRoutes.ConversationAboutMe, AboutMeAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapDelete(RunRoutes.Conversation, DeleteAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static IResult Current(OrchestrationService orchestration) =>
        orchestration.CurrentRunIds() is { Count: > 0 } runIds ? Results.Ok(new CurrentRunsView(runIds)) : Results.NoContent();

    private static IResult Conversations(HttpContext http, OrchestrationService orchestration, IConversationRetention retention) =>
        Results.Ok(new ConversationList(
            orchestration.Conversations(OwnerSessionFeature.Of(http) is { RecoveryRestricted: true }), retention.Days,
            ActionRecordLimits.RetentionDays));

    private static async Task<IResult> AboutMeAsync(Guid conversationId, OrchestrationService orchestration, CancellationToken cancellationToken) =>
        await orchestration.AboutMePrefillAsync(conversationId, cancellationToken) is { } prefill ? Results.Ok(prefill) : Results.NotFound();

    private static async Task<IResult> DeleteAsync(Guid conversationId, OrchestrationService orchestration)
    {
        var refusal = await orchestration.DeleteConversationAsync(conversationId);
        return refusal == OrchestrationRefusal.None ? Results.NoContent() : RunEndpointConventions.Refused(refusal);
    }

    private static async Task<IResult> CloseAsync(
        HttpContext http, OrchestrationService orchestration, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<CloseConversationInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.RunIds is not { Count: > 0 } runIds)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var refusal = await orchestration.CloseConversationAsync(runIds);
        return refusal == OrchestrationRefusal.None ? Results.NoContent() : RunEndpointConventions.Refused(refusal);
    }

    private static async Task<IResult> StartAsync(
        HttpContext http, OrchestrationService orchestration, PromiseOffers offers, IPromiseStore promises, ICurrentOwnerId owner,
        ILoggerFactory loggers, IOptions<JsonOptions> json, CancellationToken cancellationToken)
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

        var help = input is { HelpWithPromiseId: { } promiseId, ContinueRunId: null }
            && await offers.IsOpenAsync(owner.Value, promiseId, cancellationToken);
        var started = await orchestration.StartAsync(
            segments, input.ContinueRunId, help, Enum.TryParse<PageReach>(input.PageReach, out var reach) && Enum.IsDefined(reach) ? reach : null, input.PageRoles);
        if (started.View is not { } view)
        {
            return RunEndpointConventions.Refused(started.Refusal, started.WaitingRunId);
        }

        if (help)
        {
            await NoteHelpAsync(promises, owner.Value, input.HelpWithPromiseId!.Value, loggers);
        }

        return Results.Ok(view with { HelpDropped = input.HelpWithPromiseId is not null && !help });
    }

    /// <summary>The run has started: a count that cannot be written must not keep its view from the page.</summary>
    private static async Task NoteHelpAsync(IPromiseStore promises, int ownerId, Guid promiseId, ILoggerFactory loggers)
    {
        try
        {
            await promises.NoteHelpAsync(ownerId, promiseId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            loggers.CreateLogger(typeof(RunEndpoints).FullName!)
                .LogWarning("A use of the help was not counted: {Failure}", exception.GetType().Name);
        }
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
