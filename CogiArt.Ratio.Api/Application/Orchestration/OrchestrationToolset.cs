// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The tools one run offers its model: exactly the catalogue's accepted tools of enabled connections (the library lists nothing else),
/// each under its key "&lt;connection key&gt;__&lt;tool&gt;". The description names the app and marks a tool that waits for the owner's click;
/// the parameters are the accepted input schema's <c>properties</c> and <c>required</c> (the library's provider clients build the
/// object schema around them). For a job tool of a Dictor connection (<see cref="DictorJobProtocol.JobTools"/>) it also knows the key of
/// that connection's result tool, when that tool is offered as Allowed and read-only, so the loop can wait for a running job itself;
/// the app and tool behind every key, for the owner's notices about a call, its connection, known app and accepted argument names for the
/// record of actions,
/// which tool is the weather, which the warnings and which the search of a Visus connection, Dictor's web address behind a <c>create_draft</c> tool, for the owner's note about the draft, and Auditus' behind <c>get_note</c>, for the owner's way to the read note.
/// </summary>
public sealed class OrchestrationToolset
{
    private const string PropertiesKey = "properties";
    private const string RequiredKey = "required";
    private const string DescriptionFormat = "[{0}] {1}{2}";

    private readonly HashSet<string> _keys;
    private readonly HashSet<string> _readKeys;
    private readonly HashSet<string> _dictorKeys;
    private readonly HashSet<string> _nameKeys;
    private readonly HashSet<string> _weatherKeys;
    private readonly HashSet<string> _visusKeys;
    private readonly HashSet<string> _searchKeys;
    private readonly HashSet<string> _warningKeys;
    private readonly HashSet<string> _ownKeys;
    private readonly Dictionary<string, string> _jobWaitKeys;
    private readonly Dictionary<string, (string App, string Tool)> _targets;
    private readonly Dictionary<string, AppTarget?> _draftTargets;
    private readonly Dictionary<string, AppTarget> _noteTargets;
    private readonly Dictionary<string, (Guid Connection, ActionKnownApp? App)> _connections;

    private OrchestrationToolset(
        IReadOnlyList<LLMFunction> functions, HashSet<string> readKeys, HashSet<string> dictorKeys, HashSet<string> weatherKeys,
        Dictionary<string, string> jobWaitKeys,
        Dictionary<string, (string App, string Tool)> targets, Dictionary<string, AppTarget?> draftTargets, HashSet<string> nameKeys, HashSet<string> visusKeys, HashSet<string> ownKeys,
        HashSet<string> searchKeys, Dictionary<string, (Guid Connection, ActionKnownApp? App)> connections, HashSet<string> warningKeys,
        Dictionary<string, AppTarget> noteTargets)
    {
        _noteTargets = noteTargets;
        _warningKeys = warningKeys;
        _connections = connections;
        _searchKeys = searchKeys;
        _ownKeys = ownKeys;
        _visusKeys = visusKeys;
        _nameKeys = nameKeys;
        _draftTargets = draftTargets;
        _readKeys = readKeys;
        _dictorKeys = dictorKeys;
        _weatherKeys = weatherKeys;
        Functions = functions;
        _keys = functions.Select(function => function.Name).ToHashSet(StringComparer.Ordinal);
        _jobWaitKeys = jobWaitKeys;
        _targets = targets;
    }

    public static OrchestrationToolset Empty { get; } = new([], [], [], [], [], [], [], [], [], [], [], [], [], []);

    public IReadOnlyList<LLMFunction> Functions { get; }

    /// <param name="catalog">The library's catalogue of this owner</param>
    /// <param name="apps">Which connection is which known app</param>
    public static OrchestrationToolset From(McpClientCatalog catalog, KnownAppConnections apps)
    {
        var waitKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var tool in catalog.Tools.Where(tool => apps.MadeOwn(tool.ConnectionId) && apps.AppOf(tool.ConnectionId) == RatioKnownApps.Dictor
                     && DictorJobProtocol.JobTools.Contains(tool.ToolName, StringComparer.Ordinal)))
        {
            var wait = catalog.Tools.FirstOrDefault(candidate => candidate.ConnectionId == tool.ConnectionId
                && string.Equals(candidate.ToolName, DictorJobProtocol.GetWritingResult, StringComparison.Ordinal)
                && candidate.Policy == McpClientToolPolicy.Allowed
                && candidate.ReadOnlyHint);
            if (wait is not null)
            {
                waitKeys[tool.ToolKey] = wait.ToolKey;
            }
        }

        var targets = new Dictionary<string, (string App, string Tool)>(StringComparer.Ordinal);
        foreach (var tool in catalog.Tools)
        {
            targets[tool.ToolKey] = (tool.ConnectionName, tool.ToolName);
        }

        var readKeys = catalog.Tools.Where(tool => tool.ReadOnlyHint).Select(tool => tool.ToolKey).ToHashSet(StringComparer.Ordinal);
        var dictorKeys = catalog.Tools.Where(tool => apps.AppOf(tool.ConnectionId) == RatioKnownApps.Dictor)
            .Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var weatherKeys = catalog.Tools
            .Where(tool => apps.AppOf(tool.ConnectionId) == RatioKnownApps.Visus
                && string.Equals(tool.ToolName, VisusConnection.GetWeather, StringComparison.Ordinal))
            .Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var visusKeys = catalog.Tools.Where(tool => apps.AppOf(tool.ConnectionId) == RatioKnownApps.Visus)
            .Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var searchKeys = catalog.Tools
            .Where(tool => apps.AppOf(tool.ConnectionId) == RatioKnownApps.Visus
                && string.Equals(tool.ToolName, VisusConnection.SearchWeb, StringComparison.Ordinal))
            .Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var warningKeys = catalog.Tools
            .Where(tool => apps.AppOf(tool.ConnectionId) == RatioKnownApps.Visus
                && string.Equals(tool.ToolName, VisusConnection.GetWarnings, StringComparison.Ordinal))
            .Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var ownKeys = catalog.Tools.Where(tool => apps.MadeOwn(tool.ConnectionId)).Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var draftTargets = catalog.Tools
            .Where(tool => apps.MadeOwn(tool.ConnectionId) && apps.AppOf(tool.ConnectionId) == RatioKnownApps.Dictor
                && DictorJobProtocol.JobTools.Contains(tool.ToolName, StringComparer.Ordinal))
            .ToDictionary(tool => tool.ToolKey, tool => apps.DictorTargetOf(tool.ConnectionId), StringComparer.Ordinal);
        var noteTargets = new Dictionary<string, AppTarget>(StringComparer.Ordinal);
        foreach (var tool in catalog.Tools.Where(tool => string.Equals(tool.ToolName, AuditusWeb.NoteTool, StringComparison.Ordinal)))
        {
            if (apps.AuditusTargetOf(tool.ConnectionId) is { } auditus)
            {
                noteTargets[tool.ToolKey] = auditus;
            }
        }

        var nameKeys = catalog.Tools.Where(tool => apps.GivesNames(tool.ConnectionId)).Select(tool => tool.ToolKey)
            .ToHashSet(StringComparer.Ordinal);
        var connections = new Dictionary<string, (Guid Connection, ActionKnownApp? App)>(StringComparer.Ordinal);
        foreach (var tool in catalog.Tools)
        {
            connections[tool.ToolKey] = (tool.ConnectionId, RecordedApp(apps.AppOf(tool.ConnectionId)));
        }

        return new(catalog.Tools.Select(Function).ToList(), readKeys, dictorKeys, weatherKeys, waitKeys, targets, draftTargets, nameKeys, visusKeys, ownKeys, searchKeys, connections, warningKeys, noteTargets);
    }

    /// <summary>True when the model's function name is one of the offered tool keys (exact).</summary>
    public bool Offers(string functionName) => _keys.Contains(functionName);

    /// <summary>True when the offered tool was accepted as read-only (every other tool counts as writing, as in the library).</summary>
    public bool Reads(string functionName) => _readKeys.Contains(functionName);

    /// <summary>True when the offered tool belongs to a Dictor connection (by the server name, never the owner's label).</summary>
    public bool OfDictor(string functionName) => _dictorKeys.Contains(functionName);

    /// <summary>True when the offered tool belongs to a Visus connection (by the server name, never the owner's label).</summary>
    public bool OfVisus(string functionName) => _visusKeys.Contains(functionName);

    /// <summary>True when the search of a Visus connection is offered.</summary>
    public bool OffersSearch => _searchKeys.Count > 0;

    /// <summary>True when the offered tool is the search of a Visus connection (by the server name, never the owner's label).</summary>
    public bool Searches(string functionName) => _searchKeys.Contains(functionName);

    /// <summary>True for the search of a Visus connection a setup made.</summary>
    public bool SearchesOwn(string functionName) => Searches(functionName) && OfOwnApp(functionName);

    /// <summary>True when the offered tool's connection was made by a setup as one of Ratio's apps.</summary>
    public bool OfOwnApp(string functionName) => _ownKeys.Contains(functionName);

    /// <summary>True when names beside an answer of the offered tool are taken (<see cref="KnownAppConnections.GivesNames"/>).</summary>
    public bool GivesNames(string functionName) => _nameKeys.Contains(functionName);

    /// <summary>True when the weather of a Visus connection is offered.</summary>
    public bool OffersWeather => _weatherKeys.Count > 0;

    /// <summary>True when the offered tool is the weather of a Visus connection (by the server name, never the owner's label).</summary>
    public bool ReadsWeather(string functionName) => _weatherKeys.Contains(functionName);

    /// <summary>True when the warnings of a Visus connection are offered.</summary>
    public bool OffersWarnings => _warningKeys.Count > 0;

    /// <summary>True when the offered tool is the warnings of a Visus connection (by the server name, never the owner's label).</summary>
    public bool ReadsWarnings(string functionName) => _warningKeys.Contains(functionName);

    /// <summary>True when the offered tool is <c>create_draft</c> or <c>revise_draft</c> of a Dictor connection.</summary>
    public bool WritesDictorDraft(string functionName) =>
        AnswersDictorJob(functionName) && DictorJobProtocol.WriteTools.Contains(TargetOf(functionName).Tool, StringComparer.Ordinal);

    /// <summary>True when the offered tool is a job tool (<see cref="DictorJobProtocol.JobTools"/>) of a Dictor connection.</summary>
    public bool AnswersDictorJob(string functionName) => _draftTargets.ContainsKey(functionName);

    /// <summary>The owner's Auditus behind this tool when it reads one note (<see cref="AuditusWeb.NoteTool"/>), or null.</summary>
    public AppTarget? NoteTargetOf(string functionName) => _noteTargets.GetValueOrDefault(functionName);

    /// <summary>The Dictor behind this job tool with its web address, or null.</summary>
    public AppTarget? DraftTargetOf(string functionName) => _draftTargets.GetValueOrDefault(functionName);

    /// <summary>The key of the result tool to wait with after this job tool answered "working", or null.</summary>
    public string? JobWaitKey(string functionName) => _jobWaitKeys.GetValueOrDefault(functionName);

    /// <summary>The connection (app) name and the tool's name behind an offered function name.</summary>
    public (string App, string Tool) TargetOf(string functionName) =>
        _targets.TryGetValue(functionName, out var target) ? target : (string.Empty, functionName);

    /// <summary>The connection behind an offered function name, or null.</summary>
    public Guid? ConnectionOf(string functionName) => _connections.TryGetValue(functionName, out var found) ? found.Connection : null;

    /// <summary>The known app behind an offered function name (by the server name), or null.</summary>
    public ActionKnownApp? KnownAppOf(string functionName) => _connections.GetValueOrDefault(functionName).App;

    /// <summary>The properties of the accepted input schema of an offered tool.</summary>
    public IReadOnlySet<string> ArgumentNamesOf(string functionName) =>
        Functions.Where(function => string.Equals(function.Name, functionName, StringComparison.Ordinal))
            .SelectMany(function => function.Parameters.Keys)
            .ToHashSet(StringComparer.Ordinal);

    private static ActionKnownApp? RecordedApp(string? app) => app switch
    {
        RatioKnownApps.Auditus => ActionKnownApp.Auditus,
        RatioKnownApps.Dictor => ActionKnownApp.Dictor,
        RatioKnownApps.Visus => ActionKnownApp.Visus,
        _ => null,
    };

    private static LLMFunction Function(McpClientToolDescriptor tool)
    {
        var function = new LLMFunction
        {
            Name = tool.ToolKey,
            Description = string.Format(
                DescriptionFormat, tool.ConnectionName, string.IsNullOrWhiteSpace(tool.Title) ? tool.Description : tool.Title + ": " + tool.Description,
                tool.Policy == McpClientToolPolicy.Confirm ? OrchestrationTexts.ConfirmHint : string.Empty),
        };
        if (tool.InputSchema.ValueKind != JsonValueKind.Object)
        {
            return function;
        }

        if (tool.InputSchema.TryGetProperty(PropertiesKey, out var properties) && properties.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in properties.EnumerateObject())
            {
                function.Parameters[property.Name] = property.Value.Clone();
            }
        }

        if (tool.InputSchema.TryGetProperty(RequiredKey, out var required) && required.ValueKind == JsonValueKind.Array)
        {
            function.RequiredParameters.AddRange(required.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!));
        }

        return function;
    }
}
