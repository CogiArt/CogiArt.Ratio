// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Infrastructure.Llm;

/// <summary>
/// The tasks Ratio lets the owner give their own model in the LLM area of CogiArt.Common: <see cref="Orchestration"/> (the
/// assistant that plans and calls the tools of the connected apps; it needs a model with tool calling and uses the default model when
/// none is chosen), <see cref="Summary"/> (optional, a cheaper model for summaries; falls back to the default model) and
/// <see cref="MemoryPass"/> (the background pass that proposes what Ratio should remember; falls back to the default model) and
/// <see cref="SpeechPostProcess"/> (one call smooths and corrects dictated text with a fast model the owner picks; never falls back,
/// so without a chosen model dictated text is neither smoothed nor corrected). The labels are Ratio's texts, except the label of the
/// speech post-processing, which is the library's.
/// </summary>
public static class RatioLlmTasks
{
    public const string Orchestration = RatioLlmTaskKeys.Orchestration;
    public const string OrchestrationLabelKey = "ratio.task.orchestration";
    public const string Summary = RatioLlmTaskKeys.Summary;
    public const string SummaryLabelKey = "ratio.task.summary";
    public const string MemoryPass = RatioLlmTaskKeys.MemoryPass;
    public const string MemoryPassLabelKey = "ratio.task.memory-pass";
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
