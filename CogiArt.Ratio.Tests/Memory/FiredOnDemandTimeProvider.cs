// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// A time source whose timers never fire by themselves: the test fires the last one when the time limit is to pass, and reads how
/// many were set.
/// </summary>
internal sealed class FiredOnDemandTimeProvider : TimeProvider
{
    private Action? _fire;

    internal int Timers { get; private set; }

    internal void Fire() => _fire?.Invoke();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Timers++;
        _fire = () => callback(state);
        return base.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }
}
