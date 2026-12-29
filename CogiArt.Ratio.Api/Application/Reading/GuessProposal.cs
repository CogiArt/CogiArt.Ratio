// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>A candidate that passed the second question and is to be stored.</summary>
/// <param name="Matter">The matter</param>
/// <param name="Turn">Its turn</param>
/// <param name="RunId">The run of the message it rests on</param>
/// <param name="ConversationId">That run's conversation</param>
public sealed record GuessProposal(string Matter, GuessTurn Turn, Guid RunId, Guid ConversationId);
