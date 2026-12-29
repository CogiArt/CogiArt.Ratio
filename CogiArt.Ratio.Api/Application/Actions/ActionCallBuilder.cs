// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>
/// The one place that builds rows of the record. A call that goes to the library may have run until the library answers. A tool name comes only from the stored catalogue and only for an offered function,
/// an argument name only from the accepted input schema (any other key is counted, not named); a value is looked at to say where it
/// was found and then dropped. Whatever fails in that comparison, the argument is named and counts as not compared.
/// </summary>
public sealed class ActionCallBuilder : IActionCallBuilder
{
    private const char Nul = '\0';

    public ActionEntry Build(ActionAttempt attempt)
    {
        var name = attempt.Call.FunctionName;
        var offered = attempt.Toolset.Offers(name);
        var call = new ActionCall
        {
            Id = Guid.NewGuid(),
            RunId = attempt.RunId,
            OwnerId = attempt.OwnerId,
            Ordinal = attempt.Ordinal,
            CalledUtc = attempt.CalledUtc,
            NotRunReason = attempt.NotRunReason,
            Outcome = attempt.NotRunReason is null ? ActionCallOutcome.MayHaveRun : ActionCallOutcome.NotRun,
            HistoryCut = attempt.HistoryCut,
            PastedBefore = attempt.Sources?.PastedText == true,
            RememberedPastedBefore = attempt.Sources?.RememberedPastedText == true,
            ResultsBefore = attempt.Sources?.Connections.Count > 0,
        };
        if (!offered)
        {
            call.UnknownArguments = attempt.Call.Parameters.Count;
            return new ActionEntry(call, []);
        }

        var tool = attempt.Toolset.TargetOf(name).Tool;
        call.Tool = Fits(tool, ActionRecordLimits.ToolNameMaxChars) ? tool : null;
        call.Reads = attempt.Toolset.Reads(name);
        call.ConnectionId = attempt.Toolset.ConnectionOf(name);
        call.KnownApp = attempt.Toolset.KnownAppOf(name);

        var accepted = attempt.Toolset.ArgumentNamesOf(name);
        var places = new ArgumentPlaces(attempt.Texts, attempt.LookupFailed);
        var arguments = new List<ActionCallArgument>();
        foreach (var (key, value) in attempt.Call.Parameters)
        {
            if (!accepted.Contains(key) || !Fits(key, ActionRecordLimits.ArgumentNameMaxChars))
            {
                call.UnknownArguments++;
                continue;
            }

            var (origin, compared) = places.Find(() => TextOf(value));
            arguments.Add(new ActionCallArgument
            {
                CallId = call.Id, OwnerId = attempt.OwnerId, Position = arguments.Count, Name = key, Origin = origin, Compared = compared,
            });
        }

        return new ActionEntry(call, arguments);
    }

    public ActionRun BuildRun(Guid runId, int ownerId, Guid conversationId, DateTime startedUtc) => new()
    {
        RunId = runId, OwnerId = ownerId, ConversationId = conversationId, StartedUtc = startedUtc, StartedBy = ActionStartedBy.Owner,
    };

    private static bool Fits(string name, int maxChars) => name.Length <= maxChars && !name.Contains(Nul);

    /// <summary>The text of a text value; null for a number, a truth value, a list or an object.</summary>
    private static string? TextOf(object? value) => value switch
    {
        string text => text,
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        _ => null,
    };
}
