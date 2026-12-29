// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// A time source (a background service makes its timer on its own thread, so there is none at first) whose timers never fire by themselves: it keeps the period of the first timer it made and fires it on demand.
/// </summary>
internal sealed class RecordingTimerClock : TimeProvider
{
    private RecordingTimer? _first;

    internal TimeSpan? Period => _first?.Period;

    internal void Fire() => _first!.Fire();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new RecordingTimer(() => callback(state), period);
        _first ??= timer;
        return timer;
    }
}
