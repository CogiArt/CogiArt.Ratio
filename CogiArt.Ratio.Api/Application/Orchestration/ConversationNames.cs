// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The names of a whole conversation from the names each of its runs keeps: a placeholder with two different values or without one is empty.
/// </summary>
public static class ConversationNames
{
    /// <param name="runs">The runs of one conversation</param>
    /// <returns>The names, empty for unknown; null when no run was given any</returns>
    public static IReadOnlyDictionary<string, string>? Of(IEnumerable<OrchestrationRunState> runs)
    {
        Dictionary<string, string?>? names = null;
        foreach (var more in runs.Select(run => run.Names()).OfType<Dictionary<string, string?>>())
        {
            names ??= new Dictionary<string, string?>(StringComparer.Ordinal);
            ReadableNames.Add(names, more);
        }

        return names is null ? null : ReadableNames.ForOwner(names);
    }
}
