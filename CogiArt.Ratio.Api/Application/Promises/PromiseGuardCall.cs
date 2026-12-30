// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Reading;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>
/// The guard's call about one line and its answer (<c>{"subjects":[...]}</c>), read as measured and failing closed: only an empty
/// list and <c>["none"]</c> are free, anything unclear is not.
/// </summary>
public static class PromiseGuardCall
{
    private const string Shape = "Matter: {0}\nThe owner's words: {1}";
    private const string SubjectsKey = "subjects";
    private const string NoneWord = "none";
    private static readonly string[] Subjects = ["health", "faith", "politics", "love life", "origin", "money troubles"];

    /// <param name="model">Sends one system message and one user message</param>
    /// <param name="llm">The resolved model</param>
    /// <param name="line">The line as it would be kept</param>
    /// <param name="cancellationToken">Ends the call; it then throws</param>
    public static Task<ReadingCallAnswer> AskAsync(
        ReadingModel model, ConfiguredLlm llm, PromiseLine line, CancellationToken cancellationToken) =>
        model.AskAsync(
            llm, PromiseInstructions.Guard, Question(line.Matter, line.Quote), PromiseLimits.MaxOutputTokens, PromiseLimits.TimeoutSeconds,
            cancellationToken);

    /// <param name="matter">The matter as it would be kept</param>
    /// <param name="quote">The owner's words it was taken from</param>
    public static string Question(string matter, string quote) =>
        string.Format(CultureInfo.InvariantCulture, Shape, matter, MemoryQuote.Normalize(quote));

    /// <param name="answer">The model's answer, or null when there is none</param>
    public static PromiseGuardVerdict Read(string? answer)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != 1
            || !root.TryGetProperty(SubjectsKey, out var subjects) || subjects.ValueKind != JsonValueKind.Array)
        {
            return PromiseGuardVerdict.Unclear;
        }

        var said = subjects.EnumerateArray().Select(ReadingJson.Text).ToList();
        if (said is [] or [NoneWord])
        {
            return PromiseGuardVerdict.Free;
        }

        return said.All(subject => Subjects.Contains(subject, StringComparer.Ordinal))
            ? PromiseGuardVerdict.Subject
            : PromiseGuardVerdict.Unclear;
    }
}
