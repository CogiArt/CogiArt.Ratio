// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A house that gives a name to be called, none, or no answer, as the test sets it.</summary>
internal sealed class SwitchableCallNameReader : IAboutMeReader
{
    internal string? CallName { get; set; }

    internal bool Unreachable { get; set; }

    public Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken) =>
        Task.FromResult(new AboutMeDetails(
            Unreachable || CallName is not { } name ? new Dictionary<AboutMeKind, IReadOnlyList<string>>() : new Dictionary<AboutMeKind, IReadOnlyList<string>> { [AboutMeKind.CallName] = [name] },
            Unreachable));
}
