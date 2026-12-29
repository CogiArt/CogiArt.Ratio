// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>A shown guess with the message it rests on, read from the conversation at this moment.</summary>
public sealed record GuessView(
    Guid Id, string Matter, GuessTurn Turn, DateTime FoundUtc, DateTime ShownUtc, string Message, DateTime MessageUtc,
    Guid ConversationId, Guid RunId);
