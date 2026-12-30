// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Promises;
using CogiArt.Ratio.Api.Domain.Promises;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the promises, with the owner conventions of the runs: state with the lines, on, off and the click on a line,
/// and for the offers of help their switch, today's offer (a POST, because it notes that it was made) and the no to it.
/// The only caller of the switches, of a decision and of a no. No route starts a round and no model tool reaches any of them.
/// </summary>
public static class PromiseEndpoints
{
    public static IEndpointRouteBuilder MapRatioPromises(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(PromiseRoutes.State, StateAsync));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.On, OnAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.Off, OffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.Decision, DecideAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.OffersOn, OffersOnAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.OffersOff, OffersOffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.Offer, OfferAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(PromiseRoutes.OfferAnswer, AnswerOfferAsync).WithWriteKind(KcWriteKind.Ordinary));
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

    private static async Task<IResult> OffersOnAsync(
        IPromiseStore store, PromiseStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await store.SetOfferSwitchAsync(owner.Value, true, cancellationToken)
            ? Results.Ok(await state.ReadAsync(owner.Value, cancellationToken))
            : Results.Conflict();

    private static async Task<IResult> OffersOffAsync(
        IPromiseStore store, PromiseStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        await store.SetOfferSwitchAsync(owner.Value, false, CancellationToken.None);
        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> OfferAsync(PromiseOffers offers, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(new PromiseOfferResult(await offers.TodayAsync(owner.Value, cancellationToken)));

    private static async Task<IResult> AnswerOfferAsync(
        Guid promiseId, HttpContext http, IPromiseStore store, PromiseStateReader state, ICurrentOwnerId owner,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<PromiseOfferAnswerInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Answer != PromiseOfferAnswer.No)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        return await store.DeclineOfferAsync(owner.Value, promiseId, cancellationToken) == PromiseOutcome.NotFound
            ? Results.NotFound()
            : Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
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
