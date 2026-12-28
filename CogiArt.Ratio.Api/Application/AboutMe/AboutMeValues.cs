// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>The different values found for each field; only a field with exactly one that is not disputed is suggested.</summary>
internal sealed class AboutMeValues
{
    public HashSet<string> CallName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> AddressForm { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Gender { get; } = new(StringComparer.Ordinal);

    public HashSet<string> PostalCode { get; } = new(StringComparer.Ordinal);

    public HashSet<string> HomeTown { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Country { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<AboutMeKind> Disputed { get; } = [];

    /// <summary>Adds what one assigned sentence gave; a sentence that gave nothing disputes its field.</summary>
    /// <param name="kind">The field the sentence belongs to; the home town stands for the whole place</param>
    /// <param name="read">What was read from the sentence alone</param>
    public void Take(AboutMeKind kind, AboutMeValues read)
    {
        var gave = kind switch
        {
            AboutMeKind.CallName => read.CallName.Count,
            AboutMeKind.Gender => read.Gender.Count,
            _ => read.PostalCode.Count + read.HomeTown.Count + read.Country.Count,
        };
        if (gave == 0)
        {
            Disputed.Add(kind);
        }

        CallName.UnionWith(read.CallName);
        Gender.UnionWith(read.Gender);
        PostalCode.UnionWith(read.PostalCode);
        HomeTown.UnionWith(read.HomeTown);
        Country.UnionWith(read.Country);
    }
}
