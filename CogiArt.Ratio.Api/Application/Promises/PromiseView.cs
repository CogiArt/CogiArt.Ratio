// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Promises;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>One line as the page shows it.</summary>
/// <param name="Id">The line</param>
/// <param name="Matter">The matter</param>
/// <param name="DueOn">The day it is due, or null</param>
/// <param name="SaidUtc">When the owner said it</param>
/// <param name="Quote">The owner's words, or null for a kept line</param>
/// <param name="RunId">The run of the message, or null for a kept line</param>
/// <param name="ConversationId">Its conversation, or null for a kept line</param>
/// <param name="Kept">Whether it stays when its conversation is deleted</param>
/// <param name="End">How it was ended, or null while open; an ended line here can be taken back</param>
public sealed record PromiseView(
    Guid Id, string Matter, DateOnly? DueOn, DateTime SaidUtc, string? Quote, Guid? RunId, Guid? ConversationId, bool Kept,
    PromiseEnd? End);
