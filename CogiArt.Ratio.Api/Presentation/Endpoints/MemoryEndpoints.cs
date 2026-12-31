// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Application.Drafts;
using CogiArt.Ratio.Api.Application.Habits;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Api.Presentation.Constants;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>
/// The owner's memory routes, all with the owner conventions of the runs (cookie scheme, recovery gate, no-store; writes also need the
/// guard header): <c>GET api/memory</c> the overview with counts; <c>POST .../candidates/{id}/decision</c> accept (the candidate's
/// text), change (the owner's text as written) or reject (accept and change withdraw the item the card names, unless <c>keepBoth</c>); <c>DELETE .../candidates/{id}</c> a rejected or expired candidate;
/// <c>GET .../vectors</c> the state of the meaning search; <c>GET .../waiting</c> only the number of waiting candidates;
/// <c>PUT .../items/{id}</c> change an active item's text; <c>POST .../items/{id}/withdraw</c> withdraw (also the undo of a direct
/// command); <c>DELETE .../items/{id}</c> a withdrawn item. Every change answers with the new overview. No route calls a model and no
/// route translates. This route is one of the two places that activate an item (<c>MemoryActivationGuardTests</c>); the owner's yes to a
/// guess of the weekly reading (<c>POST .../long-turns/guesses/{id}/yes</c>) and to a supposed habit (<c>POST .../habits/{id}/yes</c>) stand
/// here for that reason, and so does the answer to the question after a change of a draft (<c>POST .../corrections/{runId}</c>). The waiting number also names the shown guesses and habits, apart from the candidates.
/// </summary>
public static class MemoryEndpoints
{
    /// <param name="app">The application's routes</param>
    public static IEndpointRouteBuilder MapRatioMemory(this IEndpointRouteBuilder app)
    {
        RunEndpointConventions.Owner(app.MapGet(MemoryRoutes.Overview, OverviewAsync));
        RunEndpointConventions.Owner(app.MapGet(MemoryRoutes.Vectors, VectorStatus));
        RunEndpointConventions.Owner(app.MapGet(MemoryRoutes.Waiting, WaitingCountAsync));
        RunEndpointConventions.Owner(app.MapPost(MemoryRoutes.CandidateDecision, DecideAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapDelete(MemoryRoutes.Candidate, DeleteCandidateAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPut(MemoryRoutes.Item, ChangeItemAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(MemoryRoutes.ItemWithdraw, WithdrawItemAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapDelete(MemoryRoutes.Item, DeleteItemAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(LongTurnRoutes.Yes, YesAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(HabitRoutes.Yes, HabitYesAsync).WithWriteKind(KcWriteKind.Ordinary));
        RunEndpointConventions.Owner(app.MapPost(CorrectionRoutes.Answer, AnswerCorrectionAsync).WithWriteKind(KcWriteKind.Ordinary));
        return app;
    }

    private static async Task<IResult> OverviewAsync(IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(await memory.OverviewAsync(owner.Value, cancellationToken));

    private static async Task<IResult> WaitingCountAsync(
        IMemoryStore memory, GuessReader guesses, HabitStateReader habits, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        Results.Ok(new MemoryWaitingCount(
            await memory.CountWaitingAsync(owner.Value, cancellationToken),
            (await guesses.ShownAsync(owner.Value, cancellationToken)).Count,
            (await habits.ShownAsync(owner.Value, cancellationToken)).Count));

    private static async Task<IResult> YesAsync(
        Guid guessId, HttpContext http, IMemoryStore memory, GuessReader guesses, ICurrentOwnerId owner, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<GuessYesInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input is null || input.Month is < LongTurnRoutes.FirstMonth or > LongTurnRoutes.LastMonth)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var guess = (await guesses.ShownAsync(owner.Value, cancellationToken)).FirstOrDefault(row => row.Id == guessId);
        if (guess is null)
        {
            return Results.NotFound();
        }

        var matter = MemoryQuote.Normalize(input.Matter ?? guess.Matter);
        if (matter.Length == 0)
        {
            return Problem(StatusCodes.Status400BadRequest, MemoryRoutes.TextInvalidTitle, MemoryRoutes.TextInvalidCode);
        }

        var pasted = KindOf(input.TextKind) != MessageSegmentKind.Speech && !string.Equals(matter, guess.Matter, StringComparison.Ordinal);
        var result = await memory.ActivateItemAsync(
            new MemoryActivation(
                owner.Value,
                MemoryKind.Project,
                GuessItemText.Of(guess.Turn, matter, input.Month),
                ReadingQuote.Of(guess.Message),
                pasted ? MemoryItemOrigin.PastedByCommand : MemoryItemOrigin.Proposed,
                null,
                null,
                null,
                MemoryKeywords.OfWords(matter),
                guessId),
            cancellationToken);
        return await AnswerAsync(result.Outcome, memory, owner, cancellationToken);
    }

    private static async Task<IResult> HabitYesAsync(
        Guid habitId, HttpContext http, IMemoryStore memory, HabitStateReader habits, ICurrentOwnerId owner, IOptions<JsonOptions> json,
        CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<HabitYesInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input is null || input.Kind is MemoryKind.Decision || input.Kind is { } given && !Enum.IsDefined(given))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        if (HasNullKeyword(input.Keywords))
        {
            return Problem(StatusCodes.Status400BadRequest, MemoryRoutes.KeywordsInvalidTitle, MemoryRoutes.KeywordsInvalidCode);
        }

        var habit = (await habits.ShownAsync(owner.Value, cancellationToken)).FirstOrDefault(row => row.Id == habitId);
        if (habit is null)
        {
            return Results.NotFound();
        }

        if ((input.Kind ?? habit.Kind) is not { } kind)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        var text = MemoryQuote.Normalize(input.Text ?? habit.Sentence);
        var pasted = KindOf(input.TextKind) != MessageSegmentKind.Speech && !string.Equals(text, habit.Sentence, StringComparison.Ordinal);
        var result = await memory.ActivateItemAsync(
            new MemoryActivation(
                owner.Value,
                kind,
                text,
                ReadingQuote.Of(habit.Messages[0].Text),
                pasted ? MemoryItemOrigin.PastedByCommand : MemoryItemOrigin.Proposed,
                null,
                null,
                null,
                MemoryKinds.IsAnchored(kind) ? input.Keywords?.OfType<string>().ToList() ?? habit.Keywords : [],
                HabitId: habitId),
            cancellationToken);
        return await AnswerAsync(result.Outcome, memory, owner, cancellationToken);
    }

    private static async Task<IResult> AnswerCorrectionAsync(
        Guid runId, HttpContext http, IMemoryStore memory, DraftStepRecorder steps, OrchestrationRunStore runs, ICurrentOwnerId owner,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<CorrectionAnswerInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Answer is not { } answer || !Enum.IsDefined(answer) || (answer == CorrectionAnswer.ChangeRule) != input.ItemId.HasValue)
        {
            return RunEndpointConventions.BodyInvalid();
        }

        // Only under the newest run of its conversation the question stands; a window that still shows an older one is too late.
        if (runs.Find(runId, owner.Value) is not { } run || runs.Conversation(owner.Value, run.ConversationId).LastOrDefault()?.Id != runId
            || run.TakeCorrection() is not { } question)
        {
            return Results.NotFound();
        }

        var outcome = MemoryOutcome.NotFound;
        try
        {
            outcome = await StoreCorrectionAsync(answer, input, question, memory, owner, cancellationToken);
        }
        finally
        {
            if (outcome != MemoryOutcome.Done)
            {
                run.ReturnCorrection(question);
            }
        }

        if (outcome == MemoryOutcome.Done && answer != CorrectionAnswer.OnlyThisTime)
        {
            await steps.MadeRuleAsync(run);
        }

        return await AnswerAsync(outcome, memory, owner, cancellationToken);
    }

    private static async Task<MemoryOutcome> StoreCorrectionAsync(
        CorrectionAnswer answer, CorrectionAnswerInput input, CorrectionQuestion question, IMemoryStore memory, ICurrentOwnerId owner,
        CancellationToken cancellationToken) =>
        answer switch
        {
            CorrectionAnswer.Remember => (await memory.ActivateItemAsync(
                new MemoryActivation(
                    owner.Value, MemoryKind.Rule, MemoryQuote.Normalize(input.Text ?? string.Empty), question.Words,
                    KindOf(input.TextKind) == MessageSegmentKind.Speech ? MemoryItemOrigin.Proposed : MemoryItemOrigin.PastedByCommand,
                    null, null, null, []),
                cancellationToken)).Outcome,
            CorrectionAnswer.ChangeRule => await ChangeRuleAsync(input, memory, owner, cancellationToken),
            _ => MemoryOutcome.Done,
        };

    private static async Task<MemoryOutcome> ChangeRuleAsync(
        CorrectionAnswerInput input, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken)
    {
        var active = await memory.ActiveItemsAsync(owner.Value, cancellationToken);
        return active.Any(item => item.Id == input.ItemId && !item.IsOwnerFact && !MemoryKinds.IsAnchored(item.Kind))
            ? await memory.ChangeItemAsync(
                owner.Value, input.ItemId!.Value, MemoryQuote.Normalize(input.Text ?? string.Empty), KindOf(input.TextKind), null, null, cancellationToken)
            : MemoryOutcome.NotFound;
    }

    private static IResult VectorStatus(MemoryVectorStatus status, IEmbeddingModel model) =>
        Results.Ok(new MemoryVectorStatusView(status.State, model.IsAvailable, status.ExtensionVersion));

    private static async Task<IResult> DecideAsync(
        Guid candidateId, HttpContext http, IMemoryStore memory, ICurrentOwnerId owner, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<MemoryDecisionInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input?.Decision is not { } decision || !Enum.IsDefined(decision) || input.Kind is { } kind && !Enum.IsDefined(kind))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        if (HasNullKeyword(input.Keywords))
        {
            return Problem(StatusCodes.Status400BadRequest, MemoryRoutes.KeywordsInvalidTitle, MemoryRoutes.KeywordsInvalidCode);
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
        var newKind = changed ? input.Kind ?? candidate.Kind : candidate.Kind;
        var result = await memory.ActivateItemAsync(
            new MemoryActivation(
                owner.Value,
                newKind,
                changed ? input.Text ?? string.Empty : candidate.ProposedText,
                candidate.OriginQuote,
                candidate.Origin == MemoryCandidateOrigin.PastedByCommand || changed && PastedChange(input, candidate.ProposedText)
                    ? MemoryItemOrigin.PastedByCommand
                    : MemoryItemOrigin.Proposed,
                candidate.Id,
                changed ? MemoryCandidateStatus.Changed : MemoryCandidateStatus.Accepted,
                input.KeepBoth ? null : candidate.ReplacesItemId,
                changed ? ChangedKeywords(input.Keywords, newKind, candidate.Keywords) : candidate.Keywords),
            cancellationToken);
        return await AnswerAsync(result.Outcome, memory, owner, cancellationToken);
    }

    private static async Task<IResult> DeleteCandidateAsync(Guid candidateId, IMemoryStore memory, ICurrentOwnerId owner, CancellationToken cancellationToken) =>
        await AnswerAsync(await memory.DeleteCandidateAsync(owner.Value, candidateId, cancellationToken), memory, owner, cancellationToken);

    private static async Task<IResult> ChangeItemAsync(
        Guid itemId, HttpContext http, IMemoryStore memory, ICurrentOwnerId owner, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var input = await BoundedJsonBody.ReadAsync<MemoryTextInput>(http.Request, json.Value.SerializerOptions, cancellationToken);
        if (input is null || input.Kind is { } kind && !Enum.IsDefined(kind))
        {
            return RunEndpointConventions.BodyInvalid();
        }

        if (HasNullKeyword(input.Keywords))
        {
            return Problem(StatusCodes.Status400BadRequest, MemoryRoutes.KeywordsInvalidTitle, MemoryRoutes.KeywordsInvalidCode);
        }

        var keywords = input.Keywords?.Select(keyword => keyword!).ToList();
        return await AnswerAsync(await memory.ChangeItemAsync(owner.Value, itemId, input.Text ?? string.Empty, KindOf(input.TextKind), input.Kind, keywords, cancellationToken), memory, owner, cancellationToken);
    }

    private static MessageSegmentKind KindOf(string? textKind) =>
        textKind == nameof(MessageSegmentKind.Speech) ? MessageSegmentKind.Speech : MessageSegmentKind.Pasted;

    private static bool PastedChange(MemoryDecisionInput input, string proposed) =>
        KindOf(input.TextKind) != MessageSegmentKind.Speech && !string.Equals(input.Text?.Trim(), proposed.Trim(), StringComparison.Ordinal);

    private static bool HasNullKeyword(IReadOnlyList<string?>? keywords) => keywords is not null && keywords.Any(keyword => keyword is null);

    private static IReadOnlyList<string> ChangedKeywords(IReadOnlyList<string?>? given, MemoryKind kind, IReadOnlyList<string> candidateKeywords) =>
        given is not null ? given.Select(keyword => keyword!).ToList() : MemoryKinds.IsAnchored(kind) ? candidateKeywords : [];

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
