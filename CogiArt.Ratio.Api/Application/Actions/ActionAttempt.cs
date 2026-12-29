// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>What is known of one attempted call when its row is built.</summary>
/// <param name="OwnerId">The owner</param>
/// <param name="RunId">The run</param>
/// <param name="Ordinal">The attempt's number within the run</param>
/// <param name="CalledUtc">When it was attempted</param>
/// <param name="Toolset">The offered tools: the only source of a tool name and of argument names</param>
/// <param name="Call">The model's call; its values are compared and dropped</param>
/// <param name="NotRunReason">Ratio's own refusal, or null when the library is asked</param>
/// <param name="HistoryCut">Earlier messages of the conversation are missing</param>
/// <param name="Sources">What had been read or pasted before the call, or null</param>
/// <param name="Texts">Collects where the values are looked up, called only when a value is compared</param>
/// <param name="LookupFailed">Told what failed while a value was compared; the row is built all the same</param>
public sealed record ActionAttempt(
    int OwnerId, Guid RunId, int Ordinal, DateTime CalledUtc, OrchestrationToolset Toolset, LLMFunctionCall Call,
    ActionNotRunReason? NotRunReason, bool HistoryCut, CardSources? Sources,
    Func<ActionSearchTexts> Texts, Action<Exception> LookupFailed);
