// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>A house within reach that holds no detail but the pastime, once it is set.</summary>
internal sealed class PastimeReader : IAboutMeReader
{
    public string? Pastime { get; set; }

    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) =>
        Task.FromResult(Pastime is null
            ? AboutMeDetails.Empty
            : new AboutMeDetails(new Dictionary<AboutMeKind, IReadOnlyList<string>> { [AboutMeKind.Hobby] = [Pastime] }));
}
