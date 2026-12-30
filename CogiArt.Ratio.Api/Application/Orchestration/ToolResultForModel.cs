// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The single way a tool result becomes model input. Content of another app is only ever passed inside the library's untrusted frame
/// and only after <see cref="InsertedValuesGuard"/>: a draft with owner-inserted values (or one too cut to check) is replaced by a fixed
/// notice; a result the guard cannot walk is withheld too (fail closed). Only in Dictor's order list the marked entries alone are
/// withheld (<see cref="DraftListSplit"/>); Ratio's text before the frame then says how many, and that the list is incomplete.
/// Dictor must also say that there are no such values: without a boolean mark a result of its reading tools and a finished draft of its
/// job tools are withheld (<see cref="RequiredInsertedMark"/>). Of a withheld job answer the
/// model learns that the draft is written when the answer readably says done, else that it may be, and in both cases not to send the
/// order again.
/// A call whose outcome is unknown is told only by the library's fixed notice (<see cref="McpClientOutcomeUnknownTexts"/>: it may have
/// run, do not retry, the owner checks in the app). Every other end of a call is told by its outcome and the library's fixed text.
/// The official warnings are the program's to show: every end of such a call but a declined or refused one is the same one result
/// (<see cref="WarningsShown"/>, <see cref="WithoutWarnings"/>).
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
    public const string DoneOutcome = "Done";

    private static readonly JsonSerializerOptions Serializer = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="functionName">The name the model called</param>
    /// <param name="result">The library's result of the call</param>
    /// <param name="ofDictor">True when the call went to a Dictor connection; without it a list is never split and no mark is required</param>
    /// <param name="ofSearch">True for the search of the Visus connection a setup made: its extracts are pages of strangers, which hold no
    /// draft of Dictor, so words in them never withhold the answer</param>
    public static JsonObject Of(string functionName, McpClientCallResult result, bool ofDictor = false, bool ofSearch = false)
    {
        if (result.Outcome == McpClientCallOutcome.OutcomeUnknown)
        {
            return OutcomeUnknown(functionName, result.ConnectionName ?? string.Empty);
        }

        if (result.Content is { } frame)
        {
            var check = ofSearch ? DraftValueCheck.Clear : InsertedValuesGuard.SafeCheck(frame);
            if (check != DraftValueCheck.Clear && ofDictor && result.Outcome == McpClientCallOutcome.Ok && DraftListSplit.Of(frame) is { } split)
            {
                return new JsonObject
                {
                    [ToolKey] = functionName,
                    [OutcomeKey] = result.Outcome.ToString(),
                    [TextKey] = string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.ListEntriesWithheld, split.Withheld),
                    [ResultKey] = split.Frame,
                };
            }

            if (check == DraftValueCheck.Clear && ofDictor && RequiredInsertedMark.IsMissing(frame))
            {
                check = DraftValueCheck.MarkMissing;
            }

            var ofJob = ofDictor && RequiredInsertedMark.IsJobAnswer(frame);
            return check switch
            {
                not DraftValueCheck.Clear when ofJob => Plain(functionName, WithheldOutcome, JobText(result, check)),
                DraftValueCheck.InsertedValues => Plain(functionName, WithheldOutcome, OrchestrationTexts.InsertedValuesWithheld),
                DraftValueCheck.Uncheckable => Plain(functionName, WithheldOutcome, OrchestrationTexts.DraftUncheckableWithheld),
                DraftValueCheck.MarkMissing => Plain(functionName, WithheldOutcome, OrchestrationTexts.InsertedMarkMissingWithheld),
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

    /// <summary>True when the model got the answer without some of its entries: only then <see cref="Of"/> puts Ratio's text beside a frame.</summary>
    /// <param name="modelResult">A result as built by <see cref="Of"/></param>
    public static bool IsPartlyWithheld(JsonObject modelResult) => modelResult.ContainsKey(TextKey) && modelResult.ContainsKey(ResultKey);

    /// <summary>A finished job whose answer is cut: nothing of it is shown.</summary>
    /// <param name="functionName">The name the model called</param>
    public static JsonObject DoneTooLong(string functionName) => Plain(functionName, DoneOutcome, OrchestrationTexts.DoneTooLong);

    /// <summary>The model's only result of a call that may have run: the library's fixed notice naming the app, nothing else.</summary>
    /// <param name="functionName">The name the model called</param>
    /// <param name="app">The connection (app) the call went to</param>
    public static JsonObject OutcomeUnknown(string functionName, string app) =>
        Plain(functionName, nameof(McpClientCallOutcome.OutcomeUnknown), McpClientOutcomeUnknownTexts.For(app));

    private static string JobText(McpClientCallResult result, DraftValueCheck check) => DictorJobStatus.Read(result) switch
    {
        DictorJobAnswer.Done when check == DraftValueCheck.InsertedValues => OrchestrationTexts.FinishedDraftWithValuesWithheld,
        DictorJobAnswer.Done => OrchestrationTexts.FinishedDraftWithheld,
        _ => OrchestrationTexts.JobAnswerWithheld,
    };

    /// <param name="functionName">The name the model called</param>
    /// <param name="outcome">The outcome name</param>
    /// <param name="text">A fixed text of Ratio or the library</param>
    public static JsonObject Plain(string functionName, string outcome, string text) => new()
    {
        [ToolKey] = functionName,
        [OutcomeKey] = outcome,
        [TextKey] = text,
    };

    /// <summary>The model's only result of a reading of the official warnings, whatever it came to.</summary>
    /// <param name="functionName">The name the model called</param>
    public static JsonObject WarningsShown(string functionName) => Plain(functionName, DoneOutcome, OrchestrationTexts.WarningsShown);

    /// <summary>
    /// A result of the warnings tool as the model may have it: a declined or refused call as it is, everything else replaced by
    /// <see cref="WarningsShown"/>.
    /// </summary>
    /// <param name="functionName">The name the model called</param>
    /// <param name="modelResult">The result as it was built</param>
    public static JsonObject WithoutWarnings(string functionName, JsonObject modelResult) =>
        modelResult[OutcomeKey]?.GetValue<string>() is DeclinedOutcome or RefusedOutcome ? modelResult : WarningsShown(functionName);

    /// <summary>A node as compact JSON, written as the model gets it.</summary>
    /// <param name="node">The node to write</param>
    internal static string Compact(JsonNode node) => node.ToJsonString(Serializer);

    /// <summary>The results of a message built by <see cref="Message"/>, or null when it cannot be read.</summary>
    /// <param name="message">A message that starts with the results header</param>
    internal static List<JsonObject>? Read(string message)
    {
        try
        {
            return JsonNode.Parse(message[OrchestrationTexts.ToolResultsHeader.Length..]) is JsonArray items && items.All(item => item is JsonObject)
                ? items.Select(item => item!.AsObject()).ToList()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <param name="results">The results of one round, in call order</param>
    public static string Message(IEnumerable<JsonObject> results) =>
        OrchestrationTexts.ToolResultsHeader + Environment.NewLine
        + new JsonArray(results.Select(result => (JsonNode)result.DeepClone()).ToArray()).ToJsonString(Serializer);
}
