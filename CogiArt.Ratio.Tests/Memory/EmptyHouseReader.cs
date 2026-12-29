// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>A house that holds no detail yet, within reach or not.</summary>
internal sealed class EmptyHouseReader(bool unreachable) : IAboutMeReader
{
    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) =>
        Task.FromResult(new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>>(), unreachable));
}
