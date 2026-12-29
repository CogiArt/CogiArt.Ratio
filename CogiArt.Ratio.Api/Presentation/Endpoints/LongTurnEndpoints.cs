// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the weekly reading, with the owner conventions of the memory page: state, on, off, the shown guesses, no, and
/// delete all. The yes stands with the memory routes, which alone activate an item. The only caller of the switch. No route starts a
/// reading and no model tool reaches any of them.
/// </summary>
public static class LongTurnEndpoints
{
    public static IEndpointRouteBuilder MapRatioLongTurns(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(LongTurnRoutes.State, StateAsync));
        RunEndpointConventions.Owner(app.MapPost(LongTurnRoutes.On, OnAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(LongTurnRoutes.Off, OffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapGet(LongTurnRoutes.Guesses, GuessesAsync));
        RunEndpointConventions.Owner(app.MapPost(LongTurnRoutes.No, NoAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapDelete(LongTurnRoutes.Guesses, DeleteAllAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> StateAsync(LongTurnStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));

    private static async Task<IResult> OnAsync(
        IReadingStore store, LongTurnStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        await store.SetLongTurnSwitchAsync(owner.Value, true, cancellationToken);
        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> OffAsync(
        IReadingStore store, LongTurnReadingRunner runner, LongTurnStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        try
        {
            await store.SetLongTurnSwitchAsync(owner.Value, false, CancellationToken.None);
        }
        finally
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> GuessesAsync(GuessReader guesses, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(new GuessList(await guesses.ShownAsync(owner.Value, cancellationToken)));

    private static async Task<IResult> NoAsync(
        Guid guessId, IReadingStore store, GuessReader guesses, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await store.DeclineGuessAsync(owner.Value, guessId, cancellationToken)
            ? Results.Ok(new GuessList(await guesses.ShownAsync(owner.Value, cancellationToken)))
            : Results.NotFound();

    private static async Task<IResult> DeleteAllAsync(
        IReadingStore store, LongTurnReadingRunner runner, LongTurnStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        runner.Cancel(owner.Value);
        try
        {
            await store.DeleteAllAsync(owner.Value, CancellationToken.None);
        }
        finally
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }
}
