// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the promises, with the owner conventions of the runs: state with the lines, on, off and the click on a line.
/// The only caller of the switch and of a decision. No route starts a round and no model tool reaches any of them.
/// </summary>
public static class PromiseEndpoints
{
    public static IEndpointRouteBuilder MapRatioPromises(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(PromiseRoutes.State, StateAsync));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.On, OnAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.Off, OffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.Decision, DecideAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> StateAsync(PromiseStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));

    private static async Task<IResult> OnAsync(
        IPromiseStore store, PromiseStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        await store.SetSwitchAsync(owner.Value, true, cancellationToken);
        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> OffAsync(
        IPromiseStore store, PromiseRunner runner, PromiseStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        try
        {
            await store.SetSwitchAsync(owner.Value, false, CancellationToken.None);
        }
        finally
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> DecideAsync(
        Guid promiseId, HttpContext http, IPromiseStore store, PromiseRunner runner, PromiseStateReader state, ICurrentOwnerId owner,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<PromiseDecisionInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision is not { } decision || !Enum.IsDefined(decision))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var outcome = await store.DecideAsync(owner.Value, promiseId, decision, cancellationToken);
        if (outcome == PromiseOutcome.NotFound)
        {
            return Results.NotFound();
        }

        if (outcome == PromiseOutcome.Halted)
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }
}
