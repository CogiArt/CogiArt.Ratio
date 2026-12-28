// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Writes the owner's details of the house into the block of the system prompt, with the library's frame (data, never instructions). Only
/// the given kinds are passed on, whatever was delivered. An unstated writing form asks for neutral language; details that
/// could not be read leave no word at all. Where details stand in the
/// frame, the model is told not to ask for them.
/// </summary>
public static class OwnerDetailsBlock
{
    /// <param name="details">What the reader of the house gave</param>
    /// <param name="kinds">The only kinds that may stand in the block</param>
    public static string Build(AboutMeDetails details, IReadOnlyList<AboutMeKind> kinds)
    {
        if (details.Unreachable)
        {
            return string.Empty;
        }

        var allowed = new AboutMeDetails(
            kinds.Where(kind => details.AllOf(kind).Count > 0).ToDictionary(kind => kind, kind => details.AllOf(kind)), details.Unreachable);
        var text = AboutMePrompt.Write(allowed);
        return text.Contains(AboutMePrompt.Begin, StringComparison.Ordinal)
            ? text + "\n" + OrchestrationTexts.NeverAskForDetails
            : text;
    }
}
