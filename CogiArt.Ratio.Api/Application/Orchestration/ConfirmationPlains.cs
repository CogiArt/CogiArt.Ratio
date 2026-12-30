// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Decides from the stored arguments whether a waiting call can be told in plain words (read from
/// <c>CogiArt.Dictor.Api/Application/Mcp/McpToolCatalog</c>): only <c>create_draft</c> and <c>revise_draft</c> of a Dictor connection,
/// with exactly the known argument names, every one in its known shape; the search of a Visus connection with words as they are sent, and its warnings without any argument. Anything else (another app, another tool, an unknown,
/// missing or differently typed argument, a null, a form Dictor does not name, a verbatim draft without a form that allows it) gets no
/// plain view, so the card shows everything as it is: the plain view must never leave out or bend a part of what is passed on.
/// </summary>
public static class ConfirmationPlains
{
    private const string Instruction = "instruction";
    private const string Template = "template";
    private const string Verbatim = "verbatim";
    private const string OrderIdKey = "orderId";
    private const string OrderIdFormat = "D";
    private const int OrderIdLength = 36;

    private static readonly string[] Forms = ["letter", "offer", "note", "markdown", "sheet", "slides"];
    private static readonly string[] VerbatimForms = ["letter", "note", "markdown"];

    /// <param name="dictor">True when the call goes to a Dictor connection</param>
    /// <param name="tool">The tool's name in that app</param>
    /// <param name="arguments">The stored arguments of the waiting call</param>
    /// <param name="search">True when the call is the search of a Visus connection</param>
    /// <param name="warnings">True when the call reads the warnings of a Visus connection</param>
    public static ConfirmationPlain? Of(bool dictor, string tool, JsonObject arguments, bool search = false, bool warnings = false) =>
        search ? Search(arguments) : warnings ? Warnings(arguments) : (dictor, tool) switch
    {
        (true, DictorJobProtocol.CreateDraft) => Create(arguments),
        (true, DictorJobProtocol.ReviseDraft) => Revise(arguments),
        _ => null,
    };

    private static ConfirmationPlain? Warnings(JsonObject arguments) =>
        arguments.Count == 0 ? new ConfirmationPlain(ConfirmationTemplate.VisusWarnings, string.Empty, null, null) : null;

    private static ConfirmationPlain? Search(JsonObject arguments) =>
        SearchQuery.Refusal(arguments) is null
            ? new ConfirmationPlain(ConfirmationTemplate.VisusSearch, Text(arguments, SearchProtocol.QueryArgument)!, null, null)
            : null;

    private static ConfirmationPlain? Create(JsonObject arguments)
    {
        if (!Only(arguments, Instruction, Template, Verbatim) || Text(arguments, Instruction) is not { } instruction)
        {
            return null;
        }

        string? form = null;
        if (arguments.ContainsKey(Template) && (form = Text(arguments, Template)) is null || form is not null && !Forms.Contains(form, StringComparer.Ordinal))
        {
            return null;
        }

        var verbatim = false;
        if (arguments.ContainsKey(Verbatim))
        {
            var kind = arguments[Verbatim]?.GetValueKind();
            if (kind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return null;
            }

            verbatim = kind == JsonValueKind.True;
        }

        if (verbatim && (form is null || !VerbatimForms.Contains(form, StringComparer.Ordinal)))
        {
            return null;
        }

        var template = verbatim ? ConfirmationTemplate.DictorSaveDraft : ConfirmationTemplate.DictorDraft;
        return new ConfirmationPlain(template, InvisibleText.Reveal(instruction), form, null);
    }

    private static ConfirmationPlain? Revise(JsonObject arguments) =>
        Only(arguments, OrderIdKey, Instruction)
        && Text(arguments, Instruction) is { } instruction
        && Text(arguments, OrderIdKey) is { } orderId
        && orderId.Length == OrderIdLength
        && Guid.TryParseExact(orderId, OrderIdFormat, out _)
            ? new ConfirmationPlain(ConfirmationTemplate.DictorReviseDraft, InvisibleText.Reveal(instruction), null, orderId)
            : null;

    private static bool Only(JsonObject arguments, params string[] known) =>
        arguments.All(argument => known.Contains(argument.Key, StringComparer.Ordinal));

    private static string? Text(JsonObject arguments, string name) =>
        arguments[name] is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.GetValue<string>() is var text
        && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;
}
