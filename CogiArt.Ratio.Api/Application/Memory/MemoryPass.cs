// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The memory pass after an answered run (scoped): one call of the model of the task <c>memory-pass</c> on the owner's own words only
/// (<see cref="MemoryPassInputBuilder"/>), with its own timeout and output cap and without the run's history. No speech in the newest
/// message: no call. An invalid output or a failed call notes nothing, and so does a pass in which a command entry was discarded (quote not in the speech
/// or shorter than <see cref="MemoryLimits.QuoteMinChars"/>, unknown pasted marker) and nothing else was stored, offered or refused for a full memory: the state is then NotNoted (a discarded proposal stays silent). When something else was noted in the same pass, the state is Done and the result flags <c>CommandDiscarded</c>, so the owner is told that the command could not be noted (also in a partial result when the pass fails after the command was discarded); the flag is true in the NotNoted case too (the UI says nothing for that state itself). An entry survives only when its quote stands in the newest
/// speech and its replacement is an active item listed in the pass input (never one of pasted text); a one-off is never stored; a command about pasted text becomes a card with the
/// pasted text verbatim (empty above <see cref="MemoryLimits.PastedVerbatimMaxChars"/>) and never names an item to replace (the model has not seen that text); a command in speech is stored active at once
/// (the second of the two places that activate), also when it repeats a waiting candidate (which is accepted with it; when that card is gone by the write, the command is stored without it) or a rejected one
/// (the rejection stays), but never twice; a command never withdraws anything: a replaced item named by the model stays active and the result
/// only names it as a possible contradiction (an unknown or foreign one is ignored); anything else that repeats a known text is dropped or becomes a waiting candidate. The
/// waiting proposals are offered at the end, also when nothing was noted. A card the pass writes is dated at the moment the pass read the
/// active items (before the model call), not at the moment of writing, so an item the owner edits during the model call counts as changed after the card was made. The five pass kinds are mapped
/// completely (an unknown one is dropped, a project never becomes a preference); a replacement is valid only for a listed item of the same group (always-on or anchored); the keywords of a
/// project or decision are cleaned with <see cref="MemoryKeywords"/>, an anchored entry without a pasted marker whose keywords clean to nothing is dropped alone, and a card made from pasted text has none.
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
        var readUtc = clock.GetUtcNow().UtcDateTime;
        var active = await memory.ActiveItemsAsync(request.OwnerId, cancellationToken);
        var rejections = await memory.RecentRejectionsAsync(request.OwnerId, MemoryLimits.PassMaxRejections, cancellationToken);
        var input = MemoryPassInputBuilder.Build(request.OwnerMessages, active, rejections);
        var activeTexts = active.ToDictionary(item => item.Id, item => item.Text);
        var activeQuotes = active.ToDictionary(item => item.Id, item => item.OriginQuote);
        var state = RunMemoryState.Done;
        var stored = new List<MemoryItemView>();
        var mayContradict = new List<MemoryContradictionView>();
        var cards = new List<MemoryCandidateView>();
        var proposals = new List<Guid>();
        var capReached = false;
        var commandDiscarded = false;
        try
        {
            if (input.HasSpeech)
            {
                var entries = await AskAsync(input, cancellationToken);
                if (entries is null)
                {
                    state = RunMemoryState.NotNoted;
                }
                else
                {
                    var waiting = await memory.WaitingCandidatesAsync(request.OwnerId, cancellationToken);
                    var activeKeys = active.Select(item => MemoryQuote.DuplicateKey(item.Text)).ToHashSet();
                    var known = new Dictionary<string, Guid?>();
                    foreach (var (text, candidateId) in waiting.Select(candidate => (candidate.ProposedText, candidate.Origin == MemoryCandidateOrigin.Proposed ? (Guid?)candidate.Id : null))
                        .Concat(rejections.Select(candidate => (candidate.ProposedText, (Guid?)null))))
                    {
                        var key = MemoryQuote.DuplicateKey(text);
                        if (!activeKeys.Contains(key))
                        {
                            known.TryAdd(key, candidateId);
                        }
                    }

                    var seen = activeKeys.Concat(known.Keys).ToHashSet();
                    var noted = false;
                    foreach (var entry in entries)
                    {
                        var outcome = await ApplyAsync(request, input, entry, readUtc, active, seen, known, stored, mayContradict, cards, proposals, cancellationToken);
                        capReached |= outcome == EntryOutcome.CapReached;
                        noted |= outcome == EntryOutcome.Noted;
                        commandDiscarded |= outcome == EntryOutcome.DiscardedCommand;
                    }

                    if (commandDiscarded && !noted && !capReached)
                    {
                        state = RunMemoryState.NotNoted;
                    }
                }
            }

            var offered = await memory.OfferAsync(request.OwnerId, request.ConversationId, cancellationToken);
            return new MemoryPassResult(state, cards.Concat(offered.Select(candidate => MemoryCandidateView.Of(candidate, activeTexts, activeQuotes))).ToList(), stored, capReached, mayContradict, CommandDiscarded: commandDiscarded);
        }
        catch (Exception exception) when (stored.Count > 0 || cards.Count > 0 || proposals.Count > 0)
        {
            logger.LogWarning("Memory pass: failed after storing ({ExceptionType})", exception.GetType().Name);
            return new MemoryPassResult(RunMemoryState.Done, cards, stored, capReached, mayContradict, Incomplete: true, CommandDiscarded: commandDiscarded);
        }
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
            var llm = await llms.ResolveForTaskAsync(RatioLlmTaskKeys.MemoryPass, timeout.Token);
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

    /// <param name="readUtc">The moment the pass read the active items; the date of every card this pass writes</param>
    /// <param name="proposals">Ids of the waiting proposals this pass wrote (a later failure still ends as a partial result)</param>
    /// <param name="seen">Duplicate keys of the active items, the known candidates and what this pass already handled</param>
    /// <param name="known">Keys of the waiting proposals (their id), the waiting pasted cards (null, a command leaves them waiting) and the recent rejections (null) a command still stores</param>
    /// <returns>What came of the entry: ignored, a command discarded as unusable, something stored or offered, or a command refused because the memory is full</returns>
    private async Task<EntryOutcome> ApplyAsync(
        MemoryPassRequest request, MemoryPassInput input, MemoryPassEntry entry, DateTime readUtc, IReadOnlyList<MemoryItem> active, HashSet<string> seen,
        Dictionary<string, Guid?> known, List<MemoryItemView> stored, List<MemoryContradictionView> mayContradict, List<MemoryCandidateView> cards,
        List<Guid> proposals, CancellationToken cancellationToken)
    {
        if (entry.Kind == MemoryPassKind.OneOff || !MemoryQuote.Occurs(entry.Quote, input.CurrentSpeech))
        {
            return Dropped(entry);
        }

        MemoryKind? mapped = entry.Kind switch
        {
            MemoryPassKind.Preference => MemoryKind.Preference,
            MemoryPassKind.Rule => MemoryKind.Rule,
            MemoryPassKind.Project => MemoryKind.Project,
            MemoryPassKind.Decision => MemoryKind.Decision,
            _ => null,
        };
        if (mapped is not { } kind)
        {
            return Dropped(entry);
        }

        if (entry.ReplacesItemId is { } replaces
            && !(input.ListedKinds.TryGetValue(replaces, out var listedKind) && MemoryKinds.IsAnchored(listedKind) == MemoryKinds.IsAnchored(kind)))
        {
            if (!entry.Command)
            {
                return EntryOutcome.Ignored;
            }

            entry = entry with { ReplacesItemId = null };
        }

        if (entry.PastedMarker is { } marker)
        {
            if (entry.Command && input.CurrentPasted.TryGetValue(marker, out var pasted))
            {
                var verbatim = pasted.Trim();
                var card = await AddCandidateAsync(
                    request, readUtc, kind, verbatim.Length <= MemoryLimits.PastedVerbatimMaxChars ? verbatim : string.Empty, entry with { ReplacesItemId = null },
                    [], MemoryCandidateOrigin.PastedByCommand, cancellationToken);
                cards.Add(MemoryCandidateView.Of(card!, active.ToDictionary(item => item.Id, item => item.Text), active.ToDictionary(item => item.Id, item => item.OriginQuote)));
                return EntryOutcome.Noted;
            }

            return Dropped(entry);
        }

        var keywords = MemoryKinds.IsAnchored(kind) ? MemoryKeywords.Clean(entry.Keywords) : [];
        if (MemoryKinds.IsAnchored(kind) && keywords.Count == 0)
        {
            return Dropped(entry);
        }

        var key = MemoryQuote.DuplicateKey(entry.Text);
        var repeatsCandidate = known.TryGetValue(key, out var candidateId);
        if (!seen.Add(key) && !(entry.Command && repeatsCandidate))
        {
            return EntryOutcome.Ignored;
        }

        if (!entry.Command)
        {
            if (await AddCandidateAsync(request, readUtc, kind, entry.Text, entry, keywords, MemoryCandidateOrigin.Proposed, cancellationToken) is not { } proposal)
            {
                return EntryOutcome.Ignored;
            }

            proposals.Add(proposal.Id);
            return EntryOutcome.Noted;
        }

        var result = await ActivateCommandAsync(request, kind, entry, keywords, candidateId, cancellationToken);
        if (result.Outcome == MemoryOutcome.NotFound && candidateId is not null)
        {
            result = await ActivateCommandAsync(request, kind, entry, keywords, null, cancellationToken);
        }

        if (result is { Outcome: MemoryOutcome.Done, Item: { } item })
        {
            known.Remove(key);
            stored.Add(MemoryItemView.Of(item));
            if (entry.ReplacesItemId is { } named && active.FirstOrDefault(row => row.Id == named) is { } old)
            {
                mayContradict.Add(new MemoryContradictionView(item.Id, old.Id, old.Text, old.OriginQuote));
            }

            return EntryOutcome.Noted;
        }

        return result.Outcome switch
        {
            MemoryOutcome.CapReached => EntryOutcome.CapReached,
            MemoryOutcome.TextInvalid or MemoryOutcome.KeywordsInvalid => EntryOutcome.DiscardedCommand,
            _ => EntryOutcome.Ignored,
        };
    }

    private static EntryOutcome Dropped(MemoryPassEntry entry) => entry.Command ? EntryOutcome.DiscardedCommand : EntryOutcome.Ignored;

    private enum EntryOutcome
    {
        Ignored,
        DiscardedCommand,
        Noted,
        CapReached,
    }

    private Task<MemoryActivationResult> ActivateCommandAsync(
        MemoryPassRequest request, MemoryKind kind, MemoryPassEntry entry, IReadOnlyList<string> keywords, Guid? candidateId, CancellationToken cancellationToken) =>
        memory.ActivateItemAsync(
            new MemoryActivation(
                request.OwnerId, kind, entry.Text, entry.Quote, MemoryItemOrigin.OwnerCommand, candidateId,
                candidateId is null ? null : MemoryCandidateStatus.Accepted, null, keywords),
            cancellationToken);

    private Task<MemoryCandidate?> AddCandidateAsync(
        MemoryPassRequest request, DateTime readUtc, MemoryKind kind, string text, MemoryPassEntry entry, IReadOnlyList<string> keywords,
        MemoryCandidateOrigin origin, CancellationToken cancellationToken) =>
        memory.AddCandidateAsync(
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
                CreatedUtc = readUtc,
                ExpiresUtc = readUtc.AddDays(MemoryLimits.CandidateExpiryDays),
                Keywords = keywords.ToList(),
            },
            cancellationToken);
}
