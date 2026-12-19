// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Domain.Memory;
using Klacks.Regista.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Klacks.Regista.Api.Presentation.Endpoints;

/// <summary>
/// The owner's memory routes, all with the owner conventions of the runs (cookie scheme, recovery gate, no-store; writes also need the
/// guard header): <c>GET api/memory</c> the overview with counts; <c>POST .../candidates/{id}/decision</c> accept (the candidate's
/// text), change (the owner's text as written) or reject; <c>DELETE .../candidates/{id}</c> a rejected or expired candidate;
/// <c>PUT .../items/{id}</c> change an active item's text; <c>POST .../items/{id}/withdraw</c> withdraw (also the undo of a direct
/// command); <c>DELETE .../items/{id}</c> a withdrawn item. Every change answers with the new overview. No route calls a model and no
/// route translates. This route is one of the two places that activate an item (<c>MemoryActivationGuardTests</c>).
/// </summary>
public static class MemoryEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRegistaMemory(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(MemoryRoutes.Overview, OverviewAsync));
        RunEndpointConventions.Owner(app.MapPost(MemoryRoutes.CandidateDecision, DecideAsync));
        RunEndpointConventions.Owner(app.MapDelete(MemoryRoutes.Candidate, DeleteCandidateAsync));
        RunEndpointConventions.Owner(app.MapPut(MemoryRoutes.Item, ChangeItemAsync));
        RunEndpointConventions.Owner(app.MapPost(MemoryRoutes.ItemWithdraw, WithdrawItemAsync));
        RunEndpointConventions.Owner(app.MapDelete(MemoryRoutes.Item, DeleteItemAsync));
        return app;
    }

    private static async Task<IResult> OverviewAsync(IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(await memory.OverviewAsync(owner.Value, cancellationToken));

    private static async Task<IResult> DecideAsync(
        Guid candidateId, HttpContext http, IMemoryStore memory, ICurrentOwnerId owner, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<MemoryDecisionInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision is not { } decision || !Enum.IsDefined(decision))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        if (decision == MemoryCandidateDecision.Reject)
        {
            return await AnswerAsync(await memory.RejectCandidateAsync(owner.Value, candidateId, cancellationToken), memory, owner, cancellationToken);
        }

        var candidate = await memory.FindWaitingCandidateAsync(owner.Value, candidateId, cancellationToken);
        if (candidate is null)
        {
            return Results.NotFound();
        }

        var changed = decision == MemoryCandidateDecision.Change;
        var result = await memory.ActivateItemAsync(
            new MemoryActivation(
                owner.Value,
                candidate.Kind,
                changed ? input.Text ?? string.Empty : candidate.ProposedText,
                candidate.OriginQuote,
                candidate.Origin == MemoryCandidateOrigin.PastedByCommand ? MemoryItemOrigin.PastedByCommand : MemoryItemOrigin.Proposed,
                candidate.Id,
                changed ? MemoryCandidateStatus.Changed : MemoryCandidateStatus.Accepted,
                candidate.ReplacesItemId,
                candidate.Keywords),
            cancellationToken);
        return await AnswerAsync(result.Outcome, memory, owner, cancellationToken);
    }

    private static async Task<IResult> DeleteCandidateAsync(Guid candidateId, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await AnswerAsync(await memory.DeleteCandidateAsync(owner.Value, candidateId, cancellationToken), memory, owner, cancellationToken);

    private static async Task<IResult> ChangeItemAsync(
        Guid itemId, HttpContext http, IMemoryStore memory, ICurrentOwnerId owner, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<MemoryTextInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input is null)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        return await AnswerAsync(await memory.ChangeItemAsync(owner.Value, itemId, input.Text ?? string.Empty, null, null, cancellationToken), memory, owner, cancellationToken);
    }

    private static async Task<IResult> WithdrawItemAsync(Guid itemId, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await AnswerAsync(await memory.WithdrawItemAsync(owner.Value, itemId, cancellationToken), memory, owner, cancellationToken);

    private static async Task<IResult> DeleteItemAsync(Guid itemId, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await AnswerAsync(await memory.DeleteItemAsync(owner.Value, itemId, cancellationToken), memory, owner, cancellationToken);

    private static async Task<IResult> AnswerAsync(MemoryOutcome outcome, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        outcome switch
        {
            MemoryOutcome.Done => Results.Ok(await memory.OverviewAsync(owner.Value, cancellationToken)),
            MemoryOutcome.TextInvalid => Problem(StatusCodes.Status400BadRequest, MemoryRoutes.TextInvalidTitle, MemoryRoutes.TextInvalidCode),
            MemoryOutcome.CapReached => Problem(StatusCodes.Status409Conflict, MemoryRoutes.MemoryFullTitle, MemoryRoutes.MemoryFullCode),
            MemoryOutcome.NotAllowed => Problem(StatusCodes.Status409Conflict, MemoryRoutes.NotAllowedTitle, MemoryRoutes.NotAllowedCode),
            MemoryOutcome.Duplicate => Problem(StatusCodes.Status409Conflict, MemoryRoutes.DuplicateTitle, MemoryRoutes.DuplicateCode),
            MemoryOutcome.ReplacedItemChanged => Problem(StatusCodes.Status409Conflict, MemoryRoutes.ReplacedItemChangedTitle, MemoryRoutes.ReplacedItemChangedCode),
            MemoryOutcome.KeywordsInvalid => Problem(StatusCodes.Status400BadRequest, MemoryRoutes.KeywordsInvalidTitle, MemoryRoutes.KeywordsInvalidCode),
            _ => Results.NotFound(),
        };

    private static IResult Problem(int status, string title, string code) =>
        Results.Problem(statusCode: status, title: title, extensions: new Dictionary<string, object?> { [MemoryRoutes.ProblemCodeKey] = code });
}
