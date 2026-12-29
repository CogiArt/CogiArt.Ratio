// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>A model call of the reading.</summary>
/// <param name="Content">The answer, or null when the call failed, was late or was cut</param>
/// <param name="InputTokens">Tokens sent, 0 when not reported</param>
/// <param name="OutputTokens">Tokens written, 0 when not reported</param>
public sealed record ReadingCallAnswer(string? Content, int InputTokens, int OutputTokens);
