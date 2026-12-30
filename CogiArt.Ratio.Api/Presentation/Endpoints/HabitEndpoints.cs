// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the supposed habits, with the owner conventions of the memory page: state with the shown ones, on, off, no and
/// delete all. The yes stands with the memory routes, which alone activate an item. The only caller of the switch. No route starts a
/// reading and no model tool reaches any of them.
/// </summary>
public static class HabitEndpoints
{
    public static IEndpointRouteBuilder MapRatioHabits(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(HabitRoutes.State, StateAsync));
        RunEndpointConventions.Owner(app.MapPost(HabitRoutes.On, OnAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(HabitRoutes.Off, OffAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(HabitRoutes.No, NoAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapDelete(HabitRoutes.State, DeleteAllAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> StateAsync(HabitStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));

    private static async Task<IResult> OnAsync(
        IHabitStore store, HabitStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        await store.SetHabitSwitchAsync(owner.Value, true, cancellationToken);
        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> OffAsync(
        IHabitStore store, HabitRunner runner, HabitStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        try
        {
            await store.SetHabitSwitchAsync(owner.Value, false, CancellationToken.None);
        }
        finally
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> NoAsync(
        Guid habitId, HttpContext http, IHabitStore store, HabitRunner runner, HabitStateReader state, ICurrentOwnerId owner,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<HabitNoInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Reason is not { } reason || !Enum.IsDefined(reason))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var outcome = await store.RefuseHabitAsync(owner.Value, habitId, reason, cancellationToken);
        if (outcome == HabitOutcome.NotFound)
        {
            return Results.NotFound();
        }

        if (outcome == HabitOutcome.Halted)
        {
            runner.Cancel(owner.Value);
        }

        return Results.Ok(await state.ReadAsync(owner.Value, cancellationToken));
    }

    private static async Task<IResult> DeleteAllAsync(
        IHabitStore store, HabitRunner runner, HabitStateReader state, ICurrentOwnerId owner, CancellationToken cancellationToken)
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
