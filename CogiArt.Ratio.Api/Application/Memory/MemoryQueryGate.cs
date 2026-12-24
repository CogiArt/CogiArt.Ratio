// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// At most one question is embedded at a time (singleton). A computation the run has given up may go on when the model ignores the
/// cancellation; until it ends no second one starts, so they never pile up.
/// </summary>
public sealed class MemoryQueryGate
{
    private int _busy;

    public bool TryEnter() => Interlocked.CompareExchange(ref _busy, 1, 0) == 0;

    public void Leave() => Volatile.Write(ref _busy, 0);
}
