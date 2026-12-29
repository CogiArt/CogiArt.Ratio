// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A timer of <see cref="RecordingTimerClock"/>.</summary>
/// <param name="fire">What the timer does when it fires</param>
/// <param name="period">The period it was made with</param>
internal sealed class RecordingTimer(Action fire, TimeSpan period) : ITimer
{
    internal TimeSpan Period { get; private set; } = period;

    internal void Fire() => fire();

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        Period = period;
        return true;
    }

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
