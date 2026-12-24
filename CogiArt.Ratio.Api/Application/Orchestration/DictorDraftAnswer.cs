// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Reads from the library's result of a finished <c>create_draft</c> call what it came to: the order only from <c>data.turn.orderId</c>
/// of Dictor's own answer with <c>status: "done"</c>, as a GUID in canonical lower-case form, of an Ok result that is no error and not
/// cut. Whether the job is done is read by <see cref="DictorJobStatus.Read"/>, the one reading of Dictor's answers; a cut answer comes
/// to nothing here (the run loop tells a done one, see <see cref="DraftNoteKind.LookInDictor"/>). A draft without a question is a draft, a question
/// without a draft is asked back; everything else is nothing.
/// </summary>
public static class DictorDraftAnswer
{
    private const string GuidFormat = "D";

    /// <param name="result">The library's final result of the call</param>
    public static DictorDraftResult? Read(McpClientCallResult result)
    {
        if (result.Outcome != McpClientCallOutcome.Ok || result.Content is not { } frame
            || !IsFalse(frame[McpClientResultFrame.IsErrorKey]) || !IsFalse(frame[McpClientResultFrame.TruncatedKey])
            || frame[McpUntrustedFrame.DataKey] is not JsonArray blocks || DictorJobStatus.Read(result) != DictorJobAnswer.Done)
        {
            return null;
        }

        return DictorJobStatus.Safely(() => blocks.Select(Turn).OfType<JsonObject>().Select(Of).FirstOrDefault(found => found is not null));
    }

    private static bool IsFalse(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.False;

    private static JsonObject? Turn(JsonNode? block)
    {
        if (block is not JsonValue text || text.GetValueKind() != JsonValueKind.String)
        {
            return null;
        }

        return JsonNode.Parse(text.GetValue<string>()) is JsonObject frame
            && frame[McpUntrustedFrame.DataKey] is JsonObject data
            && Text(data[DictorJobProtocol.StatusKey]) == DictorJobProtocol.StatusDone
                ? data[DictorJobProtocol.TurnKey] as JsonObject
                : null;
    }

    private static DictorDraftResult? Of(JsonObject turn)
    {
        if (Text(turn[DictorJobProtocol.OrderIdKey]) is not { } orderId
            || !Guid.TryParseExact(orderId, GuidFormat, out var parsed)
            || !string.Equals(parsed.ToString(GuidFormat), orderId, StringComparison.Ordinal))
        {
            return null;
        }

        var draft = turn[DictorJobProtocol.DraftKey] is JsonObject;
        var question = turn[DictorJobProtocol.QuestionKey];
        if (draft && question is null)
        {
            return new DictorDraftResult(DraftNoteKind.Ready, orderId);
        }

        return turn[DictorJobProtocol.DraftKey] is null && !string.IsNullOrWhiteSpace(Text(question))
            ? new DictorDraftResult(DraftNoteKind.AskedBack, orderId)
            : null;
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
}
