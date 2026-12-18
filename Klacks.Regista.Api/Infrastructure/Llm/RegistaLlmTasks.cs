// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Infrastructure.Llm;

/// <summary>
/// The tasks Regista lets the owner give their own model in the LLM area of Klacks.Common: <see cref="Orchestration"/> (the
/// assistant that plans and calls the tools of the connected apps; it needs a model with tool calling and uses the default model when
/// none is chosen) and <see cref="Summary"/> (optional, a cheaper model for summaries; falls back to the default model). The labels
/// are Regista's texts.
/// </summary>
public static class RegistaLlmTasks
{
    public const string Orchestration = RegistaLlmTaskKeys.Orchestration;
    public const string OrchestrationLabelKey = "regista.task.orchestration";
    public const string Summary = RegistaLlmTaskKeys.Summary;
    public const string SummaryLabelKey = "regista.task.summary";

    public static IList<KcLlmTask> All =>
    [
        new KcLlmTask(Orchestration, OrchestrationLabelKey),
        new KcLlmTask(Summary, SummaryLabelKey),
    ];
}
