// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>A time source a test moves by hand; its timestamps move with it.</summary>
/// <param name="nowUtc">The first "now"</param>
internal sealed class SteppedClock(DateTimeOffset nowUtc) : TimeProvider
{
    internal DateTimeOffset Now { get; set; } = nowUtc;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => Now;

    public override long GetTimestamp() => Now.UtcTicks;
}
