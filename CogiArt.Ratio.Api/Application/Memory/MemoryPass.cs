// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The memory pass after an answered run (scoped): one call of the model of the task <c>memory-pass</c> on the owner's own words only
/// (<see cref="MemoryPassInputBuilder"/>), with its own timeout and output cap and without the run's history. No speech in the newest
/// message (heard text counts for this): no call. With heard text anywhere in the conversation a command only proposes, like every other entry, and ends visibly: its card is offered whatever the dose, a waiting proposal of that text is offered again, and after a rejection or withdrawal only typed words bring a new card (heard words give NotNoted). An invalid output or a failed call notes nothing, and so does a pass in which a command entry was discarded (quote not in the speech
/// or shorter than <see cref="MemoryLimits.QuoteMinChars"/>, unknown pasted marker) and nothing else was stored, offered or refused for a full memory: the state is then NotNoted (a discarded proposal stays silent). When something else was noted in the same pass, the state is Done and the result flags <c>CommandDiscarded</c>, so the owner is told that the command could not be noted (also in a partial result when the pass fails after the command was discarded); the flag is true in the NotNoted case too (the UI says nothing for that state itself). A failed, timed out or invalid model call also flags <c>CheckFailed</c>, so the owner is told that nothing could be checked. An entry survives only when its quote stands in the newest
/// speech and its replacement is an active item listed in the pass input (never one of pasted text); a one-off is never stored; a command about pasted text becomes a card with the
/// pasted text verbatim (empty above <see cref="MemoryLimits.PastedVerbatimMaxChars"/>) and never names an item to replace (the model has not seen that text); a command in speech is stored active at once
/// (the second of the two places that activate), also when it repeats a waiting candidate (which is accepted with it; when that card is gone by the write, the command is stored without it) or a rejected one
/// (the rejection stays), but never twice; a command never withdraws anything: a replaced item named by the model stays active and the result
/// only names it as a possible contradiction (an unknown or foreign one is ignored); anything else that repeats a known text is dropped or becomes a waiting candidate. The
/// proposals of the conversation are offered at the end, also when nothing was noted, in the order the pass named them and by the dose of the conversation. A card the pass writes is dated at the moment the pass read the
/// active items (before the model call), not at the moment of writing, so an item the owner edits during the model call counts as changed after the card was made. The five pass kinds are mapped
/// completely (an unknown one is dropped, a project never becomes a preference); a replacement is valid for a listed item of the same group (always-on or anchored), and for one of the other group only when a keyword connects the two (<see cref="MemoryCrossGroupHint"/>); a fact about the owner is always only a proposal (also when the model calls it a command), is never proposed when "About me" already
/// holds its field, gets no card at all while Ratio is paired with the house and reaches it (its sentence is then left to the card for "About me"; so is an answer to the question about job or pastime unless it is a command), and is not bound by the limits on entries and offers; how many entries of a pass came to nothing is logged without
/// their content; the keywords of a
/// project or decision are cleaned with <see cref="MemoryKeywords"/>, an anchored entry without a pasted marker whose keywords clean to nothing takes the longer words of the owner's sentence
/// (<see cref="MemoryKeywords.OfWords"/>) and is dropped alone only when there are none either, and a card made from pasted text has none.
/// </summary>
/// <param name="memory">The owner's memory</param>
/// <param name="llms">Resolves the model of the pass</param>
/// <param name="clock">The time source</param>
/// <param name="aboutMe">The details of the house: a fact they already hold is not proposed</param>
/// <param name="pairing">Whether Ratio is paired with the house</param>
/// <param name="logger">Exception types only, never the owner's words</param>
public sealed class MemoryPass(
    IMemoryStore memory, ILlmProviderFactory llms, TimeProvider clock, IAboutMeReader aboutMe, AppLinkPairingService pairing, ILogger<MemoryPass> logger)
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
        var proposals = new MemoryPassProposals(active);
        var leftToAboutMe = new List<OwnerFactQuote>();
        var capReached = false;
        var commandDiscarded = false;
        var found = false;
        var checkFailed = false;
        try
        {
            if (input.HasSpeech)
            {
                var entries = await AskAsync(input, cancellationToken);
                if (entries is null)
                {
                    state = RunMemoryState.NotNoted;
                    checkFailed = true;
                }
                else
                {
                    var waiting = await memory.WaitingCandidatesAsync(request.OwnerId, cancellationToken);
                    var activeKeys = proposals.ActiveKeys;
                    foreach (var candidate in waiting)
                    {
                        proposals.Wait(candidate);
                    }

                    var known = new Dictionary<string, Guid?>();
                    foreach (var (text, candidateId) in waiting.Select(candidate => (candidate.ProposedText, candidate.Origin == MemoryCandidateOrigin.Proposed && !candidate.IsOwnerFact ? (Guid?)candidate.Id : null))
                        .Concat(rejections.Select(candidate => (candidate.ProposedText, (Guid?)null))))
                    {
                        var key = MemoryQuote.DuplicateKey(text);
                        if (!activeKeys.Contains(key))
                        {
                            known.TryAdd(key, candidateId);
                        }
                    }

                    var seen = activeKeys.Concat(known.Keys).ToHashSet();
                    var details = entries.Any(entry => entry.AboutOwner) ? await aboutMe.ReadAsync(fresh: false, cancellationToken) : AboutMeDetails.Empty;
                    var houseTakes = entries.Any(entry => entry.AboutField is not null) && !details.Unreachable && await pairing.IsPairedAsync(cancellationToken);
                    var discarded = 0;
                    var noted = false;
                    foreach (var entry in entries)
                    {
                        var outcome = MemoryFactText.HasPlaceholder(entry.Text) || entry.Keywords.Any(MemoryFactText.HasPlaceholder) ? Dropped(entry)
                            : entry.AboutOwner
                            ? await ProposeFactAsync(request, input, entry, readUtc, details, seen, proposals, houseTakes ? leftToAboutMe : null, cancellationToken)
                            : await ApplyAsync(request, input, entry, readUtc, active, seen, known, stored, mayContradict, cards, proposals, cancellationToken);
                        discarded += outcome is EntryOutcome.Ignored or EntryOutcome.DiscardedCommand ? 1 : 0;
                        capReached |= outcome == EntryOutcome.CapReached;
                        noted |= outcome == EntryOutcome.Noted;
                        found |= outcome == EntryOutcome.Noted
                            || ((entry.AboutOwner || entry.Kind != MemoryPassKind.OneOff) && MemoryQuote.Occurs(entry.Quote, input.CurrentSpeech));
                        commandDiscarded |= outcome == EntryOutcome.DiscardedCommand;
                    }

                    if (discarded > 0)
                    {
                        logger.LogInformation("Memory pass: {Discarded} of {Delivered} entries discarded", discarded, entries.Count);
                    }

                    if (commandDiscarded && !noted && !capReached)
                    {
                        state = RunMemoryState.NotNoted;
                    }
                }
            }

            var offer = await memory.OfferAsync(request.OwnerId, request.ConversationId, proposals.Written, proposals.Asked, cancellationToken);
            return new MemoryPassResult(state, cards.Concat(offer.Cards.Select(candidate => MemoryCandidateView.Of(candidate, activeTexts, activeQuotes))).ToList(), stored, capReached, mayContradict, CommandDiscarded: commandDiscarded, Dose: offer.Dose, LeftToAboutMe: leftToAboutMe, Found: found, CheckFailed: checkFailed);
        }
        catch (Exception exception) when (stored.Count > 0 || cards.Count > 0 || proposals.Written.Count > 0 || proposals.Asked.Count > 0 || leftToAboutMe.Count > 0 || commandDiscarded)
        {
            logger.LogWarning("Memory pass: failed after storing ({ExceptionType})", exception.GetType().Name);
            return new MemoryPassResult(RunMemoryState.Done, cards, stored, capReached, mayContradict, Incomplete: true, CommandDiscarded: commandDiscarded, LeftToAboutMe: leftToAboutMe);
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
            var entries = response.Success ? MemoryPassParser.Parse(response.Content) : null;
            if (response.Success && entries is null)
            {
                logger.LogWarning("Memory pass: the whole output was discarded as invalid");
            }

            return entries;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Memory pass: model call failed ({ExceptionType})", exception.GetType().Name);
            return null;
        }
    }

    /// <param name="readUtc">The moment the pass read the active items; the date of every card this pass writes</param>
    /// <param name="proposals">The proposals this pass wrote (a later failure still ends as a partial result), asked for by card, and every waiting one</param>
    /// <param name="seen">Duplicate keys of the active items, the known candidates and what this pass already handled</param>
    /// <param name="known">Keys of the waiting proposals (their id), the waiting pasted cards (null, a command leaves them waiting) and the recent rejections (null) a command still stores</param>
    /// <returns>What came of the entry: ignored, a command discarded as unusable, something stored or offered, or a command refused because the memory is full</returns>
    private async Task<EntryOutcome> ApplyAsync(
        MemoryPassRequest request, MemoryPassInput input, MemoryPassEntry entry, DateTime readUtc, IReadOnlyList<MemoryItem> active, HashSet<string> seen,
        Dictionary<string, Guid?> known, List<MemoryItemView> stored, List<MemoryContradictionView> mayContradict, List<MemoryCandidateView> cards,
        MemoryPassProposals proposals, CancellationToken cancellationToken)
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

        var keywords = MemoryKinds.IsAnchored(kind) ? MemoryKeywords.Clean(entry.Keywords) : [];
        if (entry.ReplacesItemId is { } replaces)
        {
            var listed = input.ListedKinds.TryGetValue(replaces, out var listedKind);
            if (!listed && !entry.Command)
            {
                return EntryOutcome.Ignored;
            }

            if (!listed || (MemoryKinds.IsAnchored(listedKind) != MemoryKinds.IsAnchored(kind)
                && !MemoryCrossGroupHint.Holds(kind, keywords, entry.Text, entry.Quote, active.First(item => item.Id == replaces))))
            {
                entry = entry with { ReplacesItemId = null };
            }
        }

        if (entry.PastedMarker is { } marker)
        {
            if (entry.Command && input.CurrentPasted.TryGetValue(marker, out var pasted))
            {
                var verbatim = pasted.Trim();
                var card = await memory.AddCandidateAsync(
                    Candidate(
                        request, input, readUtc, kind, verbatim.Length <= MemoryLimits.PastedVerbatimMaxChars ? verbatim : string.Empty,
                        entry with { ReplacesItemId = null }, [], MemoryCandidateOrigin.PastedByCommand),
                    cancellationToken);
                cards.Add(MemoryCandidateView.Of(card!, active.ToDictionary(item => item.Id, item => item.Text), active.ToDictionary(item => item.Id, item => item.OriginQuote)));
                return EntryOutcome.Noted;
            }

            return Dropped(entry);
        }

        if (MemoryKinds.IsAnchored(kind) && keywords.Count == 0)
        {
            keywords = MemoryKeywords.OfWords(entry.Quote);
            if (keywords.Count == 0)
            {
                return Dropped(entry);
            }
        }

        var key = MemoryQuote.DuplicateKey(entry.Text);
        var waiting = proposals.Waiting(key);
        var asks = AsksByCard(input, entry, proposals, key);
        if (asks && waiting is not null)
        {
            proposals.Asked.Add(waiting.Id);
            return EntryOutcome.Noted;
        }

        var repeatsCandidate = known.TryGetValue(key, out var candidateId);
        if (!seen.Add(key) && !(entry.Command && (repeatsCandidate || asks)))
        {
            return EntryOutcome.Ignored;
        }

        if (!entry.Command || input.HasHeard)
        {
            var candidate = Candidate(request, input, readUtc, kind, entry.Text, entry, keywords, MemoryCandidateOrigin.Proposed);
            return await ProposeAsync(candidate, asks, proposals, cancellationToken) ? EntryOutcome.Noted : Dropped(entry);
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

    /// <param name="leftToAboutMe">Takes the sentences that say a field of «About me» in place of a card; null while the house does not</param>
    private async Task<EntryOutcome> ProposeFactAsync(
        MemoryPassRequest request, MemoryPassInput input, MemoryPassEntry entry, DateTime readUtc, AboutMeDetails details, HashSet<string> seen,
        MemoryPassProposals proposals, List<OwnerFactQuote>? leftToAboutMe, CancellationToken cancellationToken)
    {
        // Job and pastime are left to «About me» only while the getting to know asks for them; else they are facts without a field.
        if (entry.AboutField is AboutOwnerField.Occupation or AboutOwnerField.Hobby
            && (leftToAboutMe is null || entry.Command || request.AskedFields?.Contains(entry.AboutField.Value) != true
                || !AboutOwnerFields.Empty(details, entry.AboutField.Value)))
        {
            entry = entry with { AboutField = null };
        }

        var text = entry.AboutField is null ? entry.Text : MemoryFactText.WithoutDigits(entry.Text);
        if (!MemoryQuote.Occurs(entry.Quote, input.CurrentSpeech, MemoryLimits.FactQuoteMinChars) || AboutOwnerFields.AtHouse(details, entry.AboutField)
            || MemoryFactText.HasPhoneNumber(entry.Text) || text.Length == 0)
        {
            return Dropped(entry);
        }

        var key = MemoryQuote.DuplicateKey(text);
        var waiting = proposals.Waiting(key);
        var asks = AsksByCard(input, entry, proposals, key);
        if (asks && waiting is not null)
        {
            proposals.Asked.Add(waiting.Id);
            return EntryOutcome.Noted;
        }

        if (!seen.Add(key) && !(asks && StandsTyped(input, entry)))
        {
            return Dropped(entry);
        }

        if (leftToAboutMe is not null && entry.AboutField is { } field)
        {
            leftToAboutMe.Add(new OwnerFactQuote(field, entry.Quote));
            return EntryOutcome.Noted;
        }

        var replaces = entry.ReplacesItemId is { } named && input.ListedKinds.TryGetValue(named, out var kind) && !MemoryKinds.IsAnchored(kind)
            ? named
            : (Guid?)null;
        var candidate = Candidate(
            request, input, readUtc, MemoryKind.Preference, text, entry with { ReplacesItemId = replaces }, [], MemoryCandidateOrigin.Proposed);
        return await ProposeAsync(candidate, asks, proposals, cancellationToken) ? EntryOutcome.Noted : Dropped(entry);
    }

    /// <summary>With heard text a command is answered by a card, unless the text is active already.</summary>
    private static bool AsksByCard(MemoryPassInput input, MemoryPassEntry entry, MemoryPassProposals proposals, string key) =>
        input.HasHeard && entry.Command && !proposals.ActiveKeys.Contains(key);

    private static bool StandsTyped(MemoryPassInput input, MemoryPassEntry entry) =>
        input.CurrentTyped.Any(typed => MemoryQuote.Occurs(entry.Quote, typed, entry.AboutOwner ? MemoryLimits.FactQuoteMinChars : MemoryLimits.QuoteMinChars));

    /// <param name="asks">The owner asked for a card: typed words bring one even for a text rejected or withdrawn before, heard words never</param>
    /// <returns>Whether a proposal was written</returns>
    private async Task<bool> ProposeAsync(MemoryCandidate candidate, bool asks, MemoryPassProposals proposals, CancellationToken cancellationToken)
    {
        var proposal = await memory.AddCandidateAsync(candidate, cancellationToken)
            ?? (asks && !candidate.Heard ? await memory.AskAgainAsync(candidate, cancellationToken) : null);
        if (proposal is null)
        {
            return false;
        }

        if (proposal.Id == candidate.Id)
        {
            proposals.Wrote(proposal);
        }

        if (asks)
        {
            proposals.Asked.Add(proposal.Id);
        }

        return true;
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

    private static MemoryCandidate Candidate(
        MemoryPassRequest request, MemoryPassInput input, DateTime readUtc, MemoryKind kind, string text, MemoryPassEntry entry,
        IReadOnlyList<string> keywords, MemoryCandidateOrigin origin) =>
        new()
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
            IsOwnerFact = entry.AboutOwner,
            AboutField = entry.AboutField,
            Heard = origin == MemoryCandidateOrigin.Proposed && !StandsTyped(input, entry),
        };
}
