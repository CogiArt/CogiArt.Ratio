// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>A house that, once broken, cannot be read at all: the pass fails outside its model call.</summary>
internal sealed class FailingHouseReader : IAboutMeReader
{
    internal bool Broken { get; set; }

    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) =>
        Broken
            ? throw new InvalidOperationException("house down (test)")
            : Task.FromResult(new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>>(), false));
}
