// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// The embedding model of this computer. The files are checked when the object is made and again before every load
/// (<see cref="EmbeddingModelFiles"/>); the model is loaded at first use and
/// released after <see cref="EmbeddingModelPins.IdleUnload"/> without use. One computation at a time, on its own task: a caller that
/// gives up stops waiting, while the load and the computation go on and only then release the model. A question keeps the end of a too
/// long text, a stored entry its start. A folder that does not pass
/// the check or a load that fails makes the model unavailable for the life of the process, logged once, without any text of the owner.
/// Every load writes how long it took.
/// </summary>
public sealed class OnnxEmbeddingModel : IEmbeddingModel, IDisposable
{
    private const string NotAvailable = "The embedding model is not available.";

    private readonly Func<string?> _check;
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
    /// <param name="logger">Why the model is unavailable, and load durations</param>
    public OnnxEmbeddingModel(string directory, TimeProvider clock, ILogger<OnnxEmbeddingModel> logger)
        : this(new EmbeddingModelFiles(directory).Problem, () => new OnnxEmbeddingSession(directory), clock, logger)
    {
    }

    /// <param name="check">Why the files cannot be used, or null; asked now and before every load</param>
    /// <param name="load">Loads the model</param>
    /// <param name="clock">The time source of the idle limit</param>
    /// <param name="logger">Why the model is unavailable, and load durations</param>
    internal OnnxEmbeddingModel(
        Func<string?> check, Func<IEmbeddingSession> load, TimeProvider clock, ILogger<OnnxEmbeddingModel> logger)
    {
        _check = check;
        _load = load;
        _clock = clock;
        _logger = logger;
        _idleTimer = clock.CreateTimer(_ => UnloadIfIdle(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _available = true;
        if (check() is { } problem)
        {
            Refuse(problem);
        }
    }

    public bool IsAvailable => _available;

    public string ModelId => EmbeddingModelPins.ModelId;

    internal bool IsLoaded => _session is not null;

    public Task<float[]> EmbedQueryAsync(string text, CancellationToken cancellationToken) =>
        EmbedAsync(text, EmbeddingCut.KeepEnd, cancellationToken);

    public Task<float[]> EmbedItemAsync(string text, CancellationToken cancellationToken) =>
        EmbedAsync(text, EmbeddingCut.KeepStart, cancellationToken);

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

    private Task<float[]> EmbedAsync(string text, EmbeddingCut cut, CancellationToken cancellationToken) =>
        Task.Run(() => ComputeAsync(text, cut, cancellationToken), CancellationToken.None).WaitAsync(cancellationToken);

    private async Task<float[]> ComputeAsync(string text, EmbeddingCut cut, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_available)
            {
                throw new InvalidOperationException(NotAvailable);
            }

            var session = _session ??= Load();
            try
            {
                return session.Embed(text, cut);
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
        var began = _clock.GetTimestamp();
        if (_check() is { } problem)
        {
            Refuse(problem);
            throw new InvalidOperationException(NotAvailable);
        }

        try
        {
            var session = _load();
            _logger.LogInformation(
                "The embedding model loaded in {ElapsedMs} ms.", (long)_clock.GetElapsedTime(began).TotalMilliseconds);
            return session;
        }
        catch (Exception exception)
        {
            _available = false;
            _logger.LogWarning(
                "The embedding model could not be loaded ({ExceptionType}). Memories are found by keywords only.",
                exception.GetType().Name);
            throw;
        }
    }

    private void Refuse(string problem)
    {
        _available = false;
        _logger.LogWarning("The embedding model is not used: {Reason}. Memories are found by keywords only.", problem);
    }

    /// <summary>Also runs on the timer thread, where an exception would end the process.</summary>
    private void Unload()
    {
        if (_session is not { } session)
        {
            return;
        }

        _session = null;
        try
        {
            session.Dispose();
            NativeHeap.Trim();
        }
        catch (Exception exception)
        {
            _logger.LogWarning("Releasing the embedding model failed ({ExceptionType}).", exception.GetType().Name);
        }
    }
}
