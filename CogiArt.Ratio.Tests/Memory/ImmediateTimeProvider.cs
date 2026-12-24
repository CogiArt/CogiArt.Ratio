// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// A time source whose timers fire after one millisecond whatever they were asked for, and which notes what was asked: a waiting
/// background job goes on at once in a test.
/// </summary>
internal sealed class ImmediateTimeProvider : TimeProvider
{
    public System.Collections.Concurrent.ConcurrentQueue<TimeSpan> Asked { get; } = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Asked.Enqueue(dueTime);
        return base.CreateTimer(callback, state, TimeSpan.FromMilliseconds(1), period);
    }
}
