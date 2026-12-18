// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Common.Api.McpClient.Run;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The single way a tool result becomes model input. Content of another app is only ever passed inside the library's untrusted frame
/// and only after <see cref="InsertedValuesGuard"/>: a draft with owner-inserted values (or one too cut to check) is replaced by a fixed
/// notice; a result the guard cannot walk is withheld too (fail closed). Every other end of a call is told by its outcome and the library's fixed text.
/// </summary>
public static class ToolResultForModel
{
    public const string ToolKey = "tool";
    public const string OutcomeKey = "outcome";
    public const string ResultKey = "result";
    public const string TextKey = "text";
    public const string WithheldOutcome = "Withheld";
    public const string DeclinedOutcome = "Declined";
    public const string RefusedOutcome = "Refused";
    public const string UnknownOutcome = "Unknown";

    private static readonly JsonSerializerOptions Serializer = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="functionName">The name the model called</param>
    /// <param name="result">The library's result of the call</param>
    public static JsonObject Of(string functionName, McpClientCallResult result)
    {
        if (result.Content is { } frame)
        {
            return SafeCheck(frame) switch
            {
                DraftValueCheck.InsertedValues => Plain(functionName, WithheldOutcome, OrchestrationTexts.InsertedValuesWithheld),
                DraftValueCheck.Uncheckable => Plain(functionName, WithheldOutcome, OrchestrationTexts.DraftUncheckableWithheld),
                _ => new JsonObject
                {
                    [ToolKey] = functionName,
                    [OutcomeKey] = result.Outcome.ToString(),
                    [ResultKey] = frame.DeepClone(),
                },
            };
        }

        return Plain(functionName, result.Outcome.ToString(), result.Text);
    }

    private static DraftValueCheck SafeCheck(JsonObject frame)
    {
        try
        {
            return InsertedValuesGuard.Check(frame);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return DraftValueCheck.Uncheckable;
        }
    }

    /// <param name="functionName">The name the model called</param>
    /// <param name="outcome">The outcome name</param>
    /// <param name="text">A fixed text of Regista or the library</param>
    public static JsonObject Plain(string functionName, string outcome, string text) => new()
    {
        [ToolKey] = functionName,
        [OutcomeKey] = outcome,
        [TextKey] = text,
    };

    /// <param name="results">The results of one round, in call order</param>
    public static string Message(IEnumerable<JsonObject> results) =>
        OrchestrationTexts.ToolResultsHeader + Environment.NewLine
        + new JsonArray(results.Select(result => (JsonNode)result.DeepClone()).ToArray()).ToJsonString(Serializer);
}
