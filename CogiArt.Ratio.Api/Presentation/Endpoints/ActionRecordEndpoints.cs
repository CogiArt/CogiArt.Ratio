// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Presentation.Constants;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's routes of the record of actions, with the owner conventions of the runs: <c>GET api/memory/record</c> says how many
/// calls it holds and how long one stays, <c>DELETE</c> deletes it. No route shows a row of it.
/// </summary>
public static class ActionRecordEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioActionRecord(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(ActionRecordRoutes.Record, SummaryAsync));
        RunEndpointConventions.Owner(app.MapDelete(ActionRecordRoutes.Record, DeleteAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> SummaryAsync(OrchestrationService orchestration, CancellationToken cancellationToken) =>
        Results.Ok(await orchestration.ActionRecordAsync(cancellationToken));

    private static async Task<IResult> DeleteAsync(OrchestrationService orchestration, CancellationToken cancellationToken)
    {
        var refusal = await orchestration.DeleteActionRecordAsync();
        return refusal == OrchestrationRefusal.None
            ? Results.Ok(await orchestration.ActionRecordAsync(cancellationToken))
            : RunEndpointConventions.Refused(refusal);
    }
}
