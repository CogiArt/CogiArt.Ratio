// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The caps of one owner request (configuration section <see cref="SectionName"/>). A run works in the background and stops when it
/// has used its rounds, its working time (the owner's time to decide on a waiting call does not count, waiting for a Dictor job does)
/// or its token budget; tool calls past the budget are refused and the model is told so. Waiting for a running Dictor job is done by
/// the loop itself with the result tool, without asking the model: such a question counts against <see cref="MaxJobWaitCalls"/>, not
/// against <see cref="MaxToolCallsPerRun"/> or the rounds, with a pause of <see cref="JobWaitPauseMilliseconds"/> before each. Every
/// call still uses the library's own call budget of the run, <see cref="LibraryCallsPerRun"/>, which the two caps together never pass. Beside the caps it holds
/// the switch of the conversation skills (<see cref="ConversationSkills"/>, off by default) and the emergency numbers they may name.
/// </summary>
public sealed class RatioOrchestrationOptions
{
    public const string SectionName = "Orchestration";
    public const int DefaultMaxToolCallsPerRun = 10;
    public const int DefaultMaxRounds = 6;
    public const int DefaultMaxRunSeconds = 600;
    public const int DefaultMaxRunTokens = 80_000;
    public const int DefaultMaxOutputTokens = 2_000;
    public const int DefaultMaxMessageChars = 4_000;
    public const int DefaultMaxHistoryMessages = 60;
    public const int DefaultMaxJobWaitCalls = 30;
    public const int DefaultJobWaitPauseMilliseconds = 1_000;
    public const int MaxToolCallsLimit = 50;
    public const int MaxJobWaitCallsLimit = 50;
    public const int MaxEmergencyNumbersChars = 200;
    public const int LibraryCallsPerRun = MaxToolCallsLimit + MaxJobWaitCallsLimit;

    [Range(1, MaxToolCallsLimit)]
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

    [Range(0, MaxJobWaitCallsLimit)]
    public int MaxJobWaitCalls { get; set; } = DefaultMaxJobWaitCalls;

    public bool ConversationSkills { get; set; }

    [MaxLength(MaxEmergencyNumbersChars)]
    public string EmergencyNumbers { get; set; } = string.Empty;

    [Range(0, 60_000)]
    public int JobWaitPauseMilliseconds { get; set; } = DefaultJobWaitPauseMilliseconds;
}
