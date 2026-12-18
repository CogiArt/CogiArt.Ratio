// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.McpClient.Run;
using Klacks.Common.Api.McpClient.Store;

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The tools one run offers its model: exactly the catalogue's accepted tools of enabled connections (the library lists nothing else),
/// each under its key "&lt;connection key&gt;__&lt;tool&gt;". The description names the app and marks a tool that waits for the owner's click;
/// the parameters are the accepted input schema's <c>properties</c> and <c>required</c> (the library's provider clients build the
/// object schema around them).
/// </summary>
public sealed class OrchestrationToolset
{
    private const string PropertiesKey = "properties";
    private const string RequiredKey = "required";
    private const string DescriptionFormat = "[{0}] {1}{2}";

    private readonly HashSet<string> _keys;

    private OrchestrationToolset(IReadOnlyList<LLMFunction> functions)
    {
        Functions = functions;
        _keys = functions.Select(function => function.Name).ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlyList<LLMFunction> Functions { get; }

    /// <param name="catalog">The library's catalogue of this owner</param>
    public static OrchestrationToolset From(McpClientCatalog catalog) =>
        new(catalog.Tools.Select(Function).ToList());

    /// <summary>True when the model's function name is one of the offered tool keys (exact).</summary>
    public bool Offers(string functionName) => _keys.Contains(functionName);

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
