// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A house that holds only a town.</summary>
internal sealed class TownReader(string town) : IAboutMeReader
{
    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) =>
        Task.FromResult(new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>> { [AboutMeKind.HomeTown] = [town] }));
}
