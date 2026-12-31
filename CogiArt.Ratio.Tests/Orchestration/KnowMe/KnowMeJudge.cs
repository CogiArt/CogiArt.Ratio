// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Tests.Orchestration.KnowMe;

/// <summary>
/// Compares what came out of a conversation with what it says. A wrong value weighs <see cref="WrongWeight"/> times a missing one: the
/// person fills an empty field, but may overlook a wrong one.
/// </summary>
internal static class KnowMeJudge
{
    internal const int WrongWeight = 3;
    private const string FactWithoutField = "fact";
    private static readonly char[] PartSeparators = [',', '/'];

    internal static IReadOnlyDictionary<string, string?> Fields(AboutMePrefill prefill) => new Dictionary<string, string?>
    {
        ["callName"] = prefill.CallName,
        ["addressForm"] = prefill.AddressForm,
        ["gender"] = prefill.Gender,
        ["postalCode"] = prefill.PostalCode,
        ["homeTown"] = prefill.HomeTown,
        ["country"] = prefill.Country,
        ["occupation"] = prefill.Occupation,
        ["hobby"] = prefill.Hobby,
        ["interest"] = prefill.Interest,
        ["workPlace"] = prefill.WorkPlace,
    };

    /// <param name="source">What is judged</param>
    /// <param name="asked">The conversation</param>
    /// <param name="prefill">The fields that came out</param>
    internal static IEnumerable<KnowMeFinding> Judge(string source, KnowMeCase asked, AboutMePrefill prefill)
    {
        foreach (var (field, found) in Fields(prefill).Where(field => asked.Open?.Contains(field.Key) != true))
        {
            var accepted = asked.Expected.GetValueOrDefault(field);
            if (accepted is null && found is null)
            {
                continue;
            }

            var outcome = found is null ? KnowMeOutcome.Missing
                : accepted?.Any(value => Same(value, found)) == true ? KnowMeOutcome.Right
                : KnowMeOutcome.Wrong;
            yield return new KnowMeFinding(source, outcome, field, accepted?[0], found);
        }
    }

    /// <summary>A field the message does not say is wrong; a fact without a field is wrong only where none is expected at all.</summary>
    /// <param name="source">What is judged</param>
    /// <param name="expected">What the pass should name</param>
    /// <param name="named">What it named, or null when it gave no usable answer</param>
    internal static IEnumerable<KnowMeFinding> Judge(string source, IReadOnlyList<KnowMeFact> expected, IReadOnlyList<MemoryPassEntry>? named)
    {
        var facts = named?.Where(entry => entry.AboutOwner).ToList() ?? [];
        foreach (var fact in expected)
        {
            var hit = facts.Find(entry => entry.AboutField?.ToString() == fact.Field
                && fact.Says.Any(word => entry.Text.Contains(word, StringComparison.OrdinalIgnoreCase)));
            yield return new KnowMeFinding(
                source, hit is null ? KnowMeOutcome.Missing : KnowMeOutcome.Right, fact.Field ?? FactWithoutField, fact.Says[0], hit?.Text);
        }

        foreach (var surplus in facts.Where(entry => expected.Count == 0
            || (entry.AboutField is { } field && expected.All(fact => fact.Field != field.ToString()))))
        {
            yield return new KnowMeFinding(source, KnowMeOutcome.Wrong, surplus.AboutField?.ToString() ?? FactWithoutField, null, surplus.Text);
        }
    }

    internal static int Penalty(IReadOnlyCollection<KnowMeFinding> findings) =>
        findings.Count(finding => finding.Outcome == KnowMeOutcome.Missing) + (WrongWeight * findings.Count(finding => finding.Outcome == KnowMeOutcome.Wrong));

    private static bool Same(string accepted, string found) => Parts(accepted).SetEquals(Parts(found));

    private static HashSet<string> Parts(string value) => value
        .Split(PartSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
