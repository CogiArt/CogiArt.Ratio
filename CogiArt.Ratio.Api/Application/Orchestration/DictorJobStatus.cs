// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the library's result of a Dictor job tool whether the job still runs: an Ok result whose frame data holds Dictor's own
/// frame as JSON text (or the object itself) with <c>status: "working"</c> and a <c>jobId</c> that parses as a GUID. Only the GUID is
/// taken from the untrusted result; Ratio builds the result tool's arguments itself. Anything else, an unreadable answer included, is not working.
/// Every parse and read of an answer goes through <see cref="Safely{T}"/>: a parse succeeds on a doubled key or a lone surrogate, and
/// the exception only comes at the read.
/// </summary>
public static class DictorJobStatus
{
    /// <param name="result">The library's result of a job tool call</param>
    public static Guid? WorkingJobId(McpClientCallResult result)
    {
        if (result.Outcome != McpClientCallOutcome.Ok || result.Content?[McpUntrustedFrame.DataKey] is not JsonArray items)
        {
            return null;
        }

        return items.Select(item => Safely<Guid?>(() => Working(Parse(item)))).FirstOrDefault(jobId => jobId is not null);
    }

    /// <summary>
    /// What a result of a job tool says, in Dictor's forms: an Ok answer with a <c>status</c>, or an error answer
    /// <c>{"code": ...}</c>. A framed answer Dictor's server cut is done when its data still begins with that status.
    /// </summary>
    /// <param name="result">The library's result of a job tool call or of a question about a job</param>
    public static DictorJobAnswer Read(McpClientCallResult result)
    {
        if (result.Outcome is not (McpClientCallOutcome.Ok or McpClientCallOutcome.ToolError)
            || result.Content?[McpUntrustedFrame.DataKey] is not JsonArray items)
        {
            return DictorJobAnswer.Unreadable;
        }

        var failed = result.Outcome == McpClientCallOutcome.ToolError;
        foreach (var item in items)
        {
            var answer = failed ? FailureOf(Text(item, DictorJobProtocol.CodeKey)) : StatusOf(item);
            if (answer != DictorJobAnswer.Unreadable)
            {
                return answer;
            }
        }

        return DictorJobAnswer.Unreadable;
    }

    /// <summary>What the owner is told for an ended job: the one place that maps Dictor's answers to notices.</summary>
    /// <param name="answer">What the job's answer says</param>
    /// <returns>Null when there is nothing to tell: done, working or nothing readable</returns>
    public static CallNoticeKind? NoticeOf(DictorJobAnswer answer) => answer switch
    {
        DictorJobAnswer.DoneCut => CallNoticeKind.DoneReadInApp,
        DictorJobAnswer.NoModel => CallNoticeKind.JobNoModel,
        DictorJobAnswer.ModelFailed => CallNoticeKind.JobModelFailed,
        DictorJobAnswer.RoundConflict => CallNoticeKind.JobRoundConflict,
        DictorJobAnswer.NotFound => CallNoticeKind.JobNotFound,
        DictorJobAnswer.OrderReleased => CallNoticeKind.JobOrderReleased,
        DictorJobAnswer.ForeignOrder => CallNoticeKind.JobForeignOrder,
        DictorJobAnswer.InsertedValues => CallNoticeKind.JobInsertedValues,
        DictorJobAnswer.EmptyText => CallNoticeKind.JobEmptyText,
        DictorJobAnswer.Failed => CallNoticeKind.OutcomeUnknown,
        _ => null,
    };

    private static DictorJobAnswer StatusOf(JsonNode? item) => Text(item, DictorJobProtocol.StatusKey) switch
    {
        DictorJobProtocol.StatusDone => DictorJobAnswer.Done,
        DictorJobProtocol.StatusWorking => DictorJobAnswer.Working,
        null when IsCutDone(item) => DictorJobAnswer.DoneCut,
        _ => DictorJobAnswer.Unreadable,
    };

    private static DictorJobAnswer FailureOf(string? code) => code switch
    {
        DictorJobProtocol.CodeNoModel => DictorJobAnswer.NoModel,
        DictorJobProtocol.CodeModelFailed => DictorJobAnswer.ModelFailed,
        DictorJobProtocol.CodeRoundConflict => DictorJobAnswer.RoundConflict,
        // Revoked while the job ran: the round may be stored.
        DictorJobProtocol.CodeFailed or DictorJobProtocol.CodeTokenRevoked => DictorJobAnswer.Failed,
        DictorJobProtocol.CodeNotFound => DictorJobAnswer.NotFound,
        DictorJobProtocol.CodeOrderReleased => DictorJobAnswer.OrderReleased,
        DictorJobProtocol.CodeForeignOrder => DictorJobAnswer.ForeignOrder,
        DictorJobProtocol.CodeInsertedValues => DictorJobAnswer.InsertedValues,
        DictorJobProtocol.CodeEmptyText => DictorJobAnswer.EmptyText,
        _ => DictorJobAnswer.Unreadable,
    };

    private static bool IsCutDone(JsonNode? item)
    {
        if (item is not JsonValue value || value.GetValueKind() != JsonValueKind.String || Safely(() => Parse(item)) is not null)
        {
            return false;
        }

        var text = value.GetValue<string>();
        if (!text.StartsWith(DictorJobProtocol.FrameStart, StringComparison.Ordinal))
        {
            return false;
        }

        var data = text.IndexOf(DictorJobProtocol.FrameDataStart, StringComparison.Ordinal);
        return data >= 0
            && text.AsSpan(data + DictorJobProtocol.FrameDataStart.Length).StartsWith(DictorJobProtocol.DoneDataStart, StringComparison.Ordinal);
    }

    private static string? Text(JsonNode? item, string key) => Safely(() =>
    {
        var frame = Parse(item);
        return (frame?[McpUntrustedFrame.DataKey] as JsonObject ?? frame)?[key] is JsonValue value
            && value.GetValueKind() == JsonValueKind.String
                ? value.GetValue<string>()
                : null;
    });

    /// <summary>The result of a parse and read, or default when the answer cannot be read.</summary>
    /// <param name="read">Parses and reads in one step</param>
    internal static T? Safely<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return default;
        }
    }

    private static JsonObject? Parse(JsonNode? item)
    {
        if (item is JsonObject value)
        {
            return value;
        }

        return item is JsonValue text && text.GetValueKind() == JsonValueKind.String
            ? JsonNode.Parse(text.GetValue<string>()) as JsonObject
            : null;
    }

    private static Guid? Working(JsonObject? frame)
    {
        var status = frame?[McpUntrustedFrame.DataKey] as JsonObject ?? frame;
        if (status?[DictorJobProtocol.StatusKey] is not JsonValue state || state.GetValueKind() != JsonValueKind.String
            || !string.Equals(state.GetValue<string>(), DictorJobProtocol.StatusWorking, StringComparison.Ordinal)
            || status[DictorJobProtocol.JobIdKey] is not JsonValue id || id.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        return Guid.TryParse(id.GetValue<string>(), out var jobId) ? jobId : null;
    }
}
