// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>The different values found for each field; only a field with exactly one is suggested.</summary>
internal sealed class AboutMeValues
{
    public HashSet<string> CallName { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> AddressForm { get; } = new(StringComparer.Ordinal);

    public HashSet<string> Gender { get; } = new(StringComparer.Ordinal);

    public HashSet<string> PostalCode { get; } = new(StringComparer.Ordinal);

    public HashSet<string> HomeTown { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> Country { get; } = new(StringComparer.OrdinalIgnoreCase);
}
