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

    /// <summary>Whether a postal code was read together with a town; one said alone may belong to another town.</summary>
    public bool PostalCodeWithTown { get; private set; }

    public HashSet<string> HomeTown { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Country { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<AboutMeKind> Disputed { get; } = [];

    // The first message that gave a value, per field.
    private readonly Dictionary<AboutMeKind, int> _given = [];

    /// <summary>Adds what was read from one answer or assigned sentence; false when it gave nothing for its field.</summary>
    /// <param name="kind">The field it belongs to; the home town stands for the whole place</param>
    /// <param name="message">The position of its message in the conversation</param>
    /// <param name="read">What was read from it alone</param>
    public bool Add(AboutMeKind kind, int message, AboutMeValues read)
    {
        CallName.UnionWith(read.CallName);
        AddressForm.UnionWith(read.AddressForm);
        Gender.UnionWith(read.Gender);
        PostalCode.UnionWith(read.PostalCode);
        HomeTown.UnionWith(read.HomeTown);
        Country.UnionWith(read.Country);
        PostalCodeWithTown |= read.PostalCode.Count > 0 && read.HomeTown.Count > 0;

        var gave = kind switch
        {
            AboutMeKind.CallName => read.CallName.Count,
            AboutMeKind.AddressForm => read.AddressForm.Count,
            AboutMeKind.Gender => read.Gender.Count,
            _ => read.PostalCode.Count + read.HomeTown.Count + read.Country.Count,
        };
        if (gave == 0)
        {
            return false;
        }

        _given[kind] = _given.TryGetValue(kind, out var first) ? Math.Min(first, message) : message;
        return true;
    }

    /// <summary>The position of the first message that gave the field a value, or null.</summary>
    /// <param name="kind">The field</param>
    public int? FirstGiven(AboutMeKind kind) => _given.TryGetValue(kind, out var first) ? first : null;

    /// <summary>A sentence without a value disputes its field only when it was said after the value: in a later message.</summary>
    /// <param name="kind">The field</param>
    /// <param name="message">The position of the sentence's message</param>
    public void Dispute(AboutMeKind kind, int message)
    {
        if (_given.TryGetValue(kind, out var first) && message > first)
        {
            Disputed.Add(kind);
        }
    }
}
