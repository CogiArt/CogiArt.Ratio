// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Embedding;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// A session without a model: it can be held inside a computation, counts the computations and how many ran at once, and notes
/// when it is released.
/// </summary>
internal sealed class FakeEmbeddingSession : IEmbeddingSession
{
    internal ManualResetEventSlim Running { get; } = new(false);

    internal ManualResetEventSlim Finish { get; } = new(true);

    internal bool Disposed { get; private set; }

    internal bool DisposedWhileRunning { get; private set; }

    internal int Calls => Volatile.Read(ref _calls);

    internal int MostAtOnce => Volatile.Read(ref _mostAtOnce);

    internal System.Collections.Concurrent.ConcurrentQueue<EmbeddingCut> Cuts { get; } = new();

    internal bool DisposeFails { get; set; }

    private int _calls;
    private int _now;
    private int _mostAtOnce;
    private volatile bool _inside;

    public float[] Embed(string text, EmbeddingCut cut)
    {
        Cuts.Enqueue(cut);
        _inside = true;
        Interlocked.Increment(ref _calls);
        var now = Interlocked.Increment(ref _now);
        InterlockedMax(ref _mostAtOnce, now);
        Running.Set();
        Finish.Wait();
        Interlocked.Decrement(ref _now);
        _inside = false;
        return [text.Length];
    }

    public void Dispose()
    {
        DisposedWhileRunning |= _inside;
        Disposed = true;
        if (DisposeFails)
        {
            throw new InvalidOperationException("The fake session fails to be released.");
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var seen = Volatile.Read(ref target);
        while (value > seen)
        {
            seen = Interlocked.CompareExchange(ref target, value, seen) is var before && before == seen ? value : before;
        }
    }
}
