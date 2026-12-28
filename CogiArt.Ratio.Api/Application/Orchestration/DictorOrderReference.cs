// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Names, outside the frame of a Dictor job tool's result as the model gets it, the order it came to (<see cref="DictorDraftAnswer"/>)
/// or else the job that still runs (<see cref="DictorJobStatus.WorkingJobId"/>), so a later run can keep it when the result itself is
/// no longer carried. Only a GUID in canonical form is taken from the answer, nothing else. A withheld answer (no frame) gets no id: nothing
/// of a draft with the owner's values may reach the model here, the id comes only with Dictor's order list (<see cref="DraftListSplit"/>).
/// </summary>
public static class DictorOrderReference
{
    /// <param name="modelResult">The result as the model gets it; it gets the id</param>
    /// <param name="result">The library's result of the job tool call</param>
    public static JsonObject Add(JsonObject modelResult, McpClientCallResult result)
    {
        if (!modelResult.ContainsKey(ToolResultForModel.ResultKey))
        {
            return modelResult;
        }

        if (DictorDraftAnswer.Read(result) is { } draft)
        {
            modelResult[DictorJobProtocol.OrderIdKey] = draft.OrderId;
        }
        else if (DictorJobStatus.WorkingJobId(result) is { } jobId)
        {
            modelResult[DictorJobProtocol.JobIdKey] = jobId.ToString(DictorJobProtocol.OrderIdFormat);
        }

        return modelResult;
    }
}
