// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// A time source whose "now" a test sets, for the store's dates and the lazy expiry.
/// </summary>
/// <param name="nowUtc">The first "now"</param>
internal sealed class ManualClock(DateTimeOffset nowUtc) : TimeProvider
{
    internal DateTimeOffset Now { get; set; } = nowUtc;

    public override DateTimeOffset GetUtcNow() => Now;
}
