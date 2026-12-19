// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Providers;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Domain.Memory;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The memory pass after an answered run (scoped): one call of the model of the task <c>memory-pass</c> on the owner's own words only
/// (<see cref="MemoryPassInputBuilder"/>), with its own timeout and output cap and without the run's history. No speech in the newest
/// message: no call. An invalid output or a failed call notes nothing. An entry survives only when its quote stands in the newest
/// speech and its replacement is an active item; a one-off is never stored; a command about pasted text becomes a card with the
/// pasted text verbatim (empty above <see cref="MemoryLimits.PastedVerbatimMaxChars"/>); a command in speech is stored active at once
/// (the second of the two places that activate); anything else becomes a waiting candidate. The waiting proposals are offered at the
/// end, also when nothing was noted.
/// </summary>
/// <param name="memory">The owner's memory</param>
/// <param name="llms">Resolves the model of the pass</param>
/// <param name="clock">The time source</param>
/// <param name="logger">Exception types only, never the owner's words</param>
public sealed class MemoryPass(IMemoryStore memory, ILlmProviderFactory llms, TimeProvider clock, ILogger<MemoryPass> logger)
{
    /// <param name="request">The owner, the conversation and the owner's messages</param>
    /// <param name="cancellationToken">Ends the pass on shutdown</param>
    public async Task<MemoryPassResult> RunAsync(MemoryPassRequest request, CancellationToken cancellationToken)
    {
        var active = await memory.ActiveItemsAsync(request.OwnerId, cancellationToken);
        var rejections = await memory.RecentRejectionsAsync(request.OwnerId, MemoryLimits.PassMaxRejections, cancellationToken);
        var input = MemoryPassInputBuilder.Build(request.OwnerMessages, active, rejections);
        var state = RunMemoryState.Done;
        var stored = new List<MemoryItemView>();
        var cards = new List<MemoryCandidateView>();
        var capReached = false;
        if (input.HasSpeech)
        {
            var entries = await AskAsync(input, cancellationToken);
            if (entries is null)
            {
                state = RunMemoryState.NotNoted;
            }
            else
            {
                var seen = active.Select(item => item.Text)
                    .Concat(rejections.Select(candidate => candidate.ProposedText))
                    .Concat((await memory.WaitingCandidatesAsync(request.OwnerId, cancellationToken)).Select(candidate => candidate.ProposedText))
                    .Select(MemoryQuote.DuplicateKey)
                    .ToHashSet();
                foreach (var entry in entries)
                {
                    capReached |= await ApplyAsync(request, input, entry, seen, stored, cards, cancellationToken);
                }
            }
        }

        var offered = await memory.OfferAsync(request.OwnerId, request.ConversationId, cancellationToken);
        return new MemoryPassResult(state, cards.Concat(offered.Select(MemoryCandidateView.Of)).ToList(), stored, capReached);
    }

    /// <summary>The one model call of the pass, with its own timeout and output cap; null when it failed or its output was invalid.
    /// Internal so the opt-in golden set measures exactly this call.</summary>
    /// <param name="input">The pass input</param>
    /// <param name="cancellationToken">Ends the call on shutdown</param>
    internal async Task<IReadOnlyList<MemoryPassEntry>?> AskAsync(MemoryPassInput input, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(MemoryLimits.PassTimeoutSeconds));
        try
        {
            var llm = await llms.ResolveForTaskAsync(RegistaLlmTaskKeys.MemoryPass, timeout.Token);
            if (llm is null)
            {
                return null;
            }

            var response = await llm.Provider.ProcessAsync(
                new LLMProviderRequest
                {
                    SystemPrompt = MemoryTexts.PassInstructions,
                    Message = input.Text,
                    ModelId = llm.ApiModelId,
                    MaxTokens = MemoryLimits.PassMaxOutputTokens,
                },
                timeout.Token);
            return response.Success ? MemoryPassParser.Parse(response.Content) : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Memory pass: model call failed ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    /// <returns>True when a command was refused because the memory is full</returns>
    private async Task<bool> ApplyAsync(
        MemoryPassRequest request, MemoryPassInput input, MemoryPassEntry entry, HashSet<string> seen, List<MemoryItemView> stored,
        List<MemoryCandidateView> cards, CancellationToken cancellationToken)
    {
        if (entry.Kind == MemoryPassKind.OneOff || !MemoryQuote.Occurs(entry.Quote, input.CurrentSpeech)
            || (entry.ReplacesItemId is { } replaces && !input.ActiveItemIds.Contains(replaces)))
        {
            return false;
        }

        var kind = entry.Kind == MemoryPassKind.Rule ? MemoryKind.Rule : MemoryKind.Preference;
        if (entry.PastedMarker is { } marker)
        {
            if (entry.Command && input.CurrentPasted.TryGetValue(marker, out var pasted))
            {
                var verbatim = pasted.Trim();
                var card = await AddCandidateAsync(
                    request, kind, verbatim.Length <= MemoryLimits.PastedVerbatimMaxChars ? verbatim : string.Empty, entry,
                    MemoryCandidateOrigin.PastedByCommand, cancellationToken);
                cards.Add(MemoryCandidateView.Of(card));
            }

            return false;
        }

        if (!seen.Add(MemoryQuote.DuplicateKey(entry.Text)))
        {
            return false;
        }

        if (!entry.Command)
        {
            await AddCandidateAsync(request, kind, entry.Text, entry, MemoryCandidateOrigin.Proposed, cancellationToken);
            return false;
        }

        var result = await memory.ActivateItemAsync(
            new MemoryActivation(request.OwnerId, kind, entry.Text, entry.Quote, MemoryItemOrigin.OwnerCommand, null, null, entry.ReplacesItemId),
            cancellationToken);
        if (result is { Outcome: MemoryOutcome.Done, Item: { } item })
        {
            stored.Add(MemoryItemView.Of(item));
        }

        return result.Outcome == MemoryOutcome.CapReached;
    }

    private Task<MemoryCandidate> AddCandidateAsync(
        MemoryPassRequest request, MemoryKind kind, string text, MemoryPassEntry entry, MemoryCandidateOrigin origin, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return memory.AddCandidateAsync(
            new MemoryCandidate
            {
                Id = Guid.NewGuid(),
                OwnerId = request.OwnerId,
                Kind = kind,
                ProposedText = text,
                OriginQuote = entry.Quote,
                Origin = origin,
                ConversationId = request.ConversationId,
                Status = MemoryCandidateStatus.Waiting,
                ReplacesItemId = entry.ReplacesItemId,
                OfferedInConversation = origin == MemoryCandidateOrigin.PastedByCommand ? request.ConversationId : null,
                CreatedUtc = now,
                ExpiresUtc = now.AddDays(MemoryLimits.CandidateExpiryDays),
            },
            cancellationToken);
    }
}
