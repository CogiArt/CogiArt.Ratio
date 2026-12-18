// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth;
using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Presentation.Constants;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// What every orchestration route shares: the owner's cookie scheme of the Auth area, the recovery gate (a session opened with a recovery
/// code is refused unless the route allows it one by one), <c>Cache-Control: no-store</c>, and the answer to
/// a refusal (400 message invalid, 409 busy, 404 not found). Writes are in addition covered by the request guard header and the
/// library's Origin rule, as every write of Regista.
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
    public static IResult Refused(OrchestrationRefusal refusal) => refusal switch
    {
        OrchestrationRefusal.MessageInvalid => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: RunRoutes.MessageInvalidTitle),
        OrchestrationRefusal.Busy => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: RunRoutes.BusyTitle),
        _ => Results.NotFound(),
    };

    public static IResult BodyInvalid() => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: RunRoutes.BodyInvalidTitle);
}
