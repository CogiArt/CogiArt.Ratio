// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>Everything an argument value of one call is looked up in, at the moment of the call and in memory only.</summary>
/// <param name="Speech">The owner's speech of the conversation</param>
/// <param name="Pasted">The pasted and unclassified segments of the conversation</param>
/// <param name="EarlierResults">The data of earlier results exactly as the model got them</param>
/// <param name="Prompt">The texts of the system prompt</param>
public sealed record ActionSearchTexts(
    IReadOnlyList<string> Speech, IReadOnlyList<string> Pasted, IReadOnlyList<string> EarlierResults, ActionPromptTexts Prompt);
