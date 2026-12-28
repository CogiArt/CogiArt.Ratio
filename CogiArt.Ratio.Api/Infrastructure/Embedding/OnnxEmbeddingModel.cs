// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// The embedding model of this computer. The files are checked once, when the object is made; the model is loaded at first use and
/// released after <see cref="EmbeddingModelPins.IdleUnload"/> without use. One computation at a time, on its own task: a caller that
/// gives up stops waiting, while the load and the computation go on and only then release the model. A folder that does not pass
/// the check or a load that fails makes the model unavailable for the life of the process, logged once, without any text of the owner.
/// </summary>
public sealed class OnnxEmbeddingModel : IEmbeddingModel, IDisposable
{
    private readonly Func<IEmbeddingSession> _load;
    private readonly TimeProvider _clock;
    private readonly ILogger<OnnxEmbeddingModel> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ITimer _idleTimer;
    private IEmbeddingSession? _session;
    private long _lastUsed;
    private volatile bool _available;

    /// <param name="directory">The configured model folder</param>
    /// <param name="clock">The time source of the idle limit</param>
    /// <param name="logger">Why the model is unavailable</param>
    public OnnxEmbeddingModel(string directory, TimeProvider clock, ILogger<OnnxEmbeddingModel> logger)
        : this(EmbeddingModelFiles.Problem(directory), () => new OnnxEmbeddingSession(directory), clock, logger)
    {
    }

    /// <param name="problem">Why the files cannot be used, or null</param>
    /// <param name="load">Loads the model</param>
    /// <param name="clock">The time source of the idle limit</param>
    /// <param name="logger">Why the model is unavailable</param>
    internal OnnxEmbeddingModel(
        string? problem, Func<IEmbeddingSession> load, TimeProvider clock, ILogger<OnnxEmbeddingModel> logger)
    {
        _load = load;
        _clock = clock;
        _logger = logger;
        _idleTimer = clock.CreateTimer(_ => UnloadIfIdle(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _available = problem is null;
        if (problem is not null)
        {
            logger.LogWarning("The embedding model is not used: {Reason}. Memories are found by keywords only.", problem);
        }
    }

    public bool IsAvailable => _available;

    public string ModelId => EmbeddingModelPins.ModelId;

    internal bool IsLoaded => _session is not null;

    public Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken) => EmbedAsync(text, cancellationToken);

    public Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken) => EmbedAsync(text, cancellationToken);

    public void Dispose()
    {
        _available = false;
        _idleTimer.Dispose();
        if (_gate.Wait(EmbeddingModelPins.ShutdownWait))
        {
            Unload();
            _gate.Release();
        }
    }

    internal void UnloadIfIdle()
    {
        if (!_gate.Wait(0))
        {
            return;
        }

        try
        {
            if (_session is null)
            {
                return;
            }

            var remaining = EmbeddingModelPins.IdleUnload - _clock.GetElapsedTime(_lastUsed);
            if (remaining > TimeSpan.Zero)
            {
                _idleTimer.Change(remaining, Timeout.InfiniteTimeSpan);
                return;
            }

            Unload();
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken) =>
        Task.Run(() => ComputeAsync(text, cancellationToken), CancellationToken.None).WaitAsync(cancellationToken);

    private async Task<float[]> ComputeAsync(string text, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_available)
            {
                throw new InvalidOperationException("The embedding model is not available.");
            }

            var session = _session ??= Load();
            try
            {
                return session.Embed(text);
            }
            finally
            {
                _lastUsed = _clock.GetTimestamp();
                _idleTimer.Change(EmbeddingModelPins.IdleUnload, Timeout.InfiniteTimeSpan);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private IEmbeddingSession Load()
    {
        try
        {
            return _load();
        }
        catch (Exception exception)
        {
            _available = false;
            _logger.LogWarning(
                "The embedding model could not be loaded ({ExceptionType}: {Reason}). Memories are found by keywords only.",
                exception.GetType().Name, exception.Message);
            throw;
        }
    }

    private void Unload()
    {
        if (_session is null)
        {
            return;
        }

        _session.Dispose();
        _session = null;
        NativeHeap.Trim();
    }
}
