// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the list "Still open", with the owner conventions of the runs: <c>GET api/open-items</c> the list (asks the
/// connected apps at most once in two minutes, never a model), <c>POST .../{id}/decision</c> done, not needed or undo; it answers with the new list. Nothing here
/// changes anything in another app.
/// </summary>
public static class OpenItemEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioOpenItems(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(OpenItemRoutes.List, ListAsync));
        RunEndpointConventions.Owner(app.MapPost(OpenItemRoutes.Decision, DecideAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> ListAsync(OpenItemService items, CancellationToken cancellationToken) =>
        Results.Ok(await items.ReadAsync(cancellationToken));

    private static async Task<IResult> DecideAsync(
        Guid itemId, HttpContext http, OpenItemService items, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<OpenItemDecisionInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision is not { } decision || !Enum.IsDefined(decision))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        return await items.DecideAsync(itemId, decision, cancellationToken) switch
        {
            OpenItemOutcome.Decided => Results.Ok(await items.ReadAgainAsync(cancellationToken)),
            OpenItemOutcome.NotAllowed => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: OpenItemRoutes.NotAllowedTitle),
            _ => Results.NotFound(),
        };
    }
}
