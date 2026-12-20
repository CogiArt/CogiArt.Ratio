// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Infrastructure.Llm;

/// <summary>
/// The tasks Regista lets the owner give their own model in the LLM area of Klacks.Common: <see cref="Orchestration"/> (the
/// assistant that plans and calls the tools of the connected apps; it needs a model with tool calling and uses the default model when
/// none is chosen), <see cref="Summary"/> (optional, a cheaper model for summaries; falls back to the default model) and
/// <see cref="MemoryPass"/> (the background pass that proposes what Regista should remember; falls back to the default model) and
/// <see cref="SpeechPostProcess"/> (one call smooths and corrects dictated text with a fast model the owner picks; never falls back,
/// so without a chosen model dictated text is neither smoothed nor corrected). The labels are Regista's texts, except the label of the
/// speech post-processing, which is the library's.
/// </summary>
public static class RegistaLlmTasks
{
    public const string Orchestration = RegistaLlmTaskKeys.Orchestration;
    public const string OrchestrationLabelKey = "regista.task.orchestration";
    public const string Summary = RegistaLlmTaskKeys.Summary;
    public const string SummaryLabelKey = "regista.task.summary";
    public const string MemoryPass = RegistaLlmTaskKeys.MemoryPass;
    public const string MemoryPassLabelKey = "regista.task.memory-pass";
    public const string SpeechPostProcess = LlmTaskKeys.SpeechPostProcess;
    public const string SpeechPostProcessLabelKey = "ai-settings.task.label.speech-postprocess";

    public static IList<KcLlmTask> All =>
    [
        new KcLlmTask(Orchestration, OrchestrationLabelKey),
        new KcLlmTask(Summary, SummaryLabelKey),
        new KcLlmTask(MemoryPass, MemoryPassLabelKey),
        new KcLlmTask(SpeechPostProcess, SpeechPostProcessLabelKey, FallbackToDefault: false),
    ];
}
