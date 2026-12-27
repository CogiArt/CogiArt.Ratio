// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Embedding;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// A session without a model: it can be held inside a computation and notes when it is released.
/// </summary>
internal sealed class FakeEmbeddingSession : IEmbeddingSession
{
    internal ManualResetEventSlim Running { get; } = new(false);

    internal ManualResetEventSlim Finish { get; } = new(true);

    internal bool Disposed { get; private set; }

    internal bool DisposedWhileRunning { get; private set; }

    private volatile bool _inside;

    public float[] Embed(string text)
    {
        _inside = true;
        Running.Set();
        Finish.Wait();
        _inside = false;
        return [text.Length];
    }

    public void Dispose()
    {
        DisposedWhileRunning |= _inside;
        Disposed = true;
    }
}
