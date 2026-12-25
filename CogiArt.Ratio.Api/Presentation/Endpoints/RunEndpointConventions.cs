// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// What every orchestration route shares: the owner's cookie scheme of the Auth area, the recovery gate (a session opened with a recovery
/// code is refused unless the route allows it one by one), <c>Cache-Control: no-store</c>, and the answer to
/// a refusal (400 message invalid, 409 busy, 409 with the code and the waiting run's id while a confirmation card waits, 404 not found). Writes are in addition covered by the request guard header and the
/// library's Origin rule, as every write of Ratio.
/// </summary>
public static class RunEndpointConventions
{
    /// <param name="builder">The route</param>
    public static RouteHandlerBuilder Owner(RouteHandlerBuilder builder)
    {
        builder.RequireScheme(KcAuthOptions.DefaultSchemeName).RequireUnrestrictedOwnerSession();
        builder.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = RunRoutes.NoStore;
            return await next(context);
        });
        return builder;
    }

    /// <param name="refusal">Why the request was not taken</param>
    /// <param name="waitingRunId">The run whose card refuses the request; nothing else of it is answered</param>
    public static IResult Refused(OrchestrationRefusal refusal, Guid? waitingRunId = null) => refusal switch
    {
        OrchestrationRefusal.ConfirmationWaiting => Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: RunRoutes.ConfirmationWaitingTitle,
            extensions: new Dictionary<string, object?>
            {
                [RunRoutes.ProblemCodeKey] = RunRoutes.ConfirmationWaitingCode,
                [RunRoutes.WaitingRunIdKey] = waitingRunId,
            }),
        OrchestrationRefusal.MessageInvalid => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: RunRoutes.MessageInvalidTitle),
        OrchestrationRefusal.Busy => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: RunRoutes.BusyTitle),
        _ => Results.NotFound(),
    };

    /// <summary>The answer to a step that is done on Ratio's own page: 403 with the header the shared page reads, as the library answers.</summary>
    /// <param name="http">The request</param>
    public static IResult OwnPage(HttpContext http)
    {
        http.Response.Headers[KcFreshSignIn.HeaderName] = KcFreshSignIn.OwnPageValue;
        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: RunRoutes.OwnPageTitle);
    }

    public static IResult BodyInvalid() => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: RunRoutes.BodyInvalidTitle);
}
