// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// A one-shot timer of <see cref="IdleClock"/>.
/// </summary>
/// <param name="clock">Whose time counts</param>
/// <param name="fire">What a due timer does</param>
internal sealed class IdleTimer(IdleClock clock, Action fire) : ITimer
{
    private long? _due;

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        _due = dueTime == Timeout.InfiniteTimeSpan ? null : clock.GetTimestamp() + dueTime.Ticks;
        return true;
    }

    internal void FireWhenDue(long now)
    {
        if (_due <= now)
        {
            _due = null;
            fire();
        }
    }

    public void Dispose() => _due = null;

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
