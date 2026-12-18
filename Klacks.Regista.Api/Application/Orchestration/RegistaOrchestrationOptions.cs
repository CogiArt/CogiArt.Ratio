// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The caps of one owner request (configuration section <see cref="SectionName"/>). A run stops when it has used its rounds, its
/// working time (the owner's time to decide on a waiting call does not count) or its token budget; tool calls past the budget are
/// refused and the model is told so.
/// </summary>
public sealed class RegistaOrchestrationOptions
{
    public const string SectionName = "Orchestration";
    public const int DefaultMaxToolCallsPerRun = 10;
    public const int DefaultMaxRounds = 6;
    public const int DefaultMaxRunSeconds = 180;
    public const int DefaultMaxRunTokens = 80_000;
    public const int DefaultMaxOutputTokens = 2_000;
    public const int DefaultMaxMessageChars = 4_000;
    public const int DefaultMaxHistoryMessages = 20;

    [Range(1, 100)]
    public int MaxToolCallsPerRun { get; set; } = DefaultMaxToolCallsPerRun;

    [Range(1, 20)]
    public int MaxRounds { get; set; } = DefaultMaxRounds;

    [Range(1, 1_800)]
    public int MaxRunSeconds { get; set; } = DefaultMaxRunSeconds;

    [Range(1, 2_000_000)]
    public int MaxRunTokens { get; set; } = DefaultMaxRunTokens;

    [Range(100, 32_000)]
    public int MaxOutputTokens { get; set; } = DefaultMaxOutputTokens;

    [Range(1, 32_000)]
    public int MaxMessageChars { get; set; } = DefaultMaxMessageChars;

    [Range(0, 200)]
    public int MaxHistoryMessages { get; set; } = DefaultMaxHistoryMessages;
}
