// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A house that gives every kind, also those Ratio never asks for, each with an invented marker value.</summary>
internal sealed class EveryDetailReader : IAboutMeReader
{
    internal static readonly AboutMeKind[] NeverToAModel = [AboutMeKind.Street, AboutMeKind.PostalCode, AboutMeKind.Phone];
    internal static readonly AboutMeKind[] Family = [AboutMeKind.BirthYear, AboutMeKind.MaritalStatus, AboutMeKind.Child];

    internal static AboutMeDetails All { get; } = new(AboutMeKinds.All.ToDictionary(
        kind => kind, kind => (IReadOnlyList<string>)[kind == AboutMeKind.AddressForm ? AboutMeRules.Formal : Marker(kind)]));

    internal static string Marker(AboutMeKind kind) => "marker-" + AboutMeKinds.Key(kind) + "-7q";

    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) => Task.FromResult(All);
}
